using System.Diagnostics;
using Chat.Auth.Diagnostics;
using Chat.Infrastructure.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using OpenTelemetry.Trace;
using Konscious.Security.Cryptography;
using System.Security.Cryptography;
using System.Text;

namespace Chat.Auth.Security;

public sealed class PasswordHasher : IPasswordHasher, IAsyncDisposable
{
    private readonly IMemoryCache _cache;
    private readonly MemoryCacheEntryOptions _cacheOptions;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 3;
    private const int MemorySizeKb = 2048; // 2MB
    private const int DegreeOfParallelism = 4;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(DegreeOfParallelism, DegreeOfParallelism);
    private readonly IAppTracer _tracer;

    public PasswordHasher(IMemoryCache cache, IAppTracer tracer)
    {
        _cache = cache;
        _tracer = tracer;
        _cacheOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(3)
        };
    }

    public async Task<string> HashAsync(string password, CancellationToken cancellationToken = default)
    {
        using var activity = _tracer.StartActivity("crypto.hash_password", ActivityKind.Internal);
        var sw = Stopwatch.StartNew();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        sw.Stop();
        activity?.SetTag("crypto.queue_wait_ms", sw.Elapsed.TotalMilliseconds);
        activity?.SetTag("crypto.semaphore_count", _gate.CurrentCount);
        AuthMetrics.PasswordQueueWaitMs.Record(sw.Elapsed.TotalMilliseconds);
        try
        {
            sw.Restart();
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
            {
                Salt = salt,
                DegreeOfParallelism = DegreeOfParallelism,
                MemorySize = MemorySizeKb,
                Iterations = Iterations
            };
            var hash = await Task.Run(() => argon2.GetBytes(HashSize), cancellationToken);
            sw.Stop();
            activity?.SetTag("crypto.hash_duration_ms", sw.Elapsed.TotalMilliseconds);
            activity?.SetTag("crypto.work_factor", Iterations);
            activity?.SetTag("crypto.hash_length", hash.Length);
            AuthMetrics.PasswordHashDurationMs.Record(sw.Elapsed.TotalMilliseconds);
            return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> VerifyAsync(string password, string passwordHash, CancellationToken cancellationToken = default)
    {
        using var activity = _tracer.StartActivity("crypto.verify_password", ActivityKind.Internal);
        var sw = Stopwatch.StartNew();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        sw.Stop();
        activity?.SetTag("crypto.queue_wait_ms", sw.Elapsed.TotalMilliseconds);
        activity?.SetTag("crypto.semaphore_count", _gate.CurrentCount);
        AuthMetrics.PasswordQueueWaitMs.Record(sw.Elapsed.TotalMilliseconds);
        try
        {
            sw.Restart();
            bool cacheHit = _cache.TryGetValue(passwordHash, out bool cachedResult);
            activity?.SetTag("crypto.verify_cache_hit", cacheHit);
            if (cacheHit)
            {
                activity?.SetTag("crypto.verify_duration_ms", 0);
                activity?.SetTag("crypto.verify_result", cachedResult);
                AuthMetrics.PasswordVerifyDurationMs.Record(0);
                return cachedResult;
            }
            var parts = passwordHash.Split('.');
            if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
                return false;
            var salt = Convert.FromBase64String(parts[1]);
            var hashBytes = Convert.FromBase64String(parts[2]);
            var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
            {
                Salt = salt,
                DegreeOfParallelism = DegreeOfParallelism,
                MemorySize = MemorySizeKb,
                Iterations = iterations
            };
            var testHash = await Task.Run(() => argon2.GetBytes(HashSize), cancellationToken);
            sw.Stop();
            var result = CryptographicOperations.FixedTimeEquals(hashBytes, testHash);
            activity?.SetTag("crypto.verify_duration_ms", sw.Elapsed.TotalMilliseconds);
            activity?.SetTag("crypto.verify_result", result);
            AuthMetrics.PasswordVerifyDurationMs.Record(sw.Elapsed.TotalMilliseconds);
            if (result)
                _cache.Set(passwordHash, true, _cacheOptions);
            return result;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
