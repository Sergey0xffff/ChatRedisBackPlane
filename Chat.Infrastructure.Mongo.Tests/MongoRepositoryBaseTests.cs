using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using MongoDB.Driver;
using Xunit;

namespace Chat.Infrastructure.Mongo.Tests;

public class TestEntity
{
    public string Id { get; set; } = string.Empty;
    public int Value { get; set; }
}

public class MongoRepositoryBaseTests
{
    private sealed class TestRepository : MongoRepositoryBase<TestEntity>
    {
        public TestRepository(IMongoDatabase database)
            : base(database, "TestEntities")
        {
        }
    }

    [Fact]
    public async Task Insert_Calls_InsertOneAsync_Once()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>();
        var databaseMock = new Mock<IMongoDatabase>();
        databaseMock
            .Setup(d => d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(collectionMock.Object);

        var repo = new TestRepository(databaseMock.Object);
        var entity = new TestEntity { Id = "1", Value = 10 };

        // Act
        await repo.InsertAsync(entity);

        // Assert
        collectionMock.Verify(c => c.InsertOneAsync(entity, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_Calls_ReplaceOneAsync_Once()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>();
        var databaseMock = new Mock<IMongoDatabase>();
        databaseMock
            .Setup(d => d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(collectionMock.Object);

        var repo = new TestRepository(databaseMock.Object);
        var entity = new TestEntity { Id = "id-1", Value = 42 };

        // Act
        await repo.UpdateAsync(entity.Id, entity);

        // Assert
        collectionMock.Verify(c => c.ReplaceOneAsync(
            It.IsAny<FilterDefinition<TestEntity>>(),
            entity,
            It.Is<ReplaceOptions>(o => o.IsUpsert == false),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateFields_Calls_UpdateOneAsync_Once()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>();
        var databaseMock = new Mock<IMongoDatabase>();
        databaseMock
            .Setup(d => d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(collectionMock.Object);

        var repo = new TestRepository(databaseMock.Object);
        var update = Builders<TestEntity>.Update.Set(e => e.Value, 99);

        // Act
        await repo.UpdateFieldsAsync("some-id", update);

        // Assert
        collectionMock.Verify(c => c.UpdateOneAsync(
            It.IsAny<FilterDefinition<TestEntity>>(),
            update,
            It.Is<UpdateOptions>(o => o.IsUpsert == false),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_Calls_DeleteOneAsync_Once()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>();
        collectionMock
            .Setup(c => c.DeleteOneAsync(It.IsAny<FilterDefinition<TestEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<DeleteResult>(dr => dr.IsAcknowledged == true && dr.DeletedCount == 1));

        var databaseMock = new Mock<IMongoDatabase>();
        databaseMock
            .Setup(d => d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(collectionMock.Object);

        var repo = new TestRepository(databaseMock.Object);

        // Act
        await repo.DeleteAsync("Z1");

        // Assert
        collectionMock.Verify(c => c.DeleteOneAsync(
            It.IsAny<FilterDefinition<TestEntity>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CountAsync_Calls_CountDocumentsAsync()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>();
        collectionMock
            .Setup(c => c.CountDocumentsAsync(
                It.IsAny<FilterDefinition<TestEntity>>(),
                It.IsAny<CountOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(0L);

        var databaseMock = new Mock<IMongoDatabase>();
        databaseMock
            .Setup(d => d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(collectionMock.Object);

        var repo = new TestRepository(databaseMock.Object);

        // Act
        var count = await repo.CountAsync();

        // Assert
        count.Should().Be(0);
        collectionMock.Verify(c => c.CountDocumentsAsync(
            It.IsAny<FilterDefinition<TestEntity>>(),
            It.IsAny<CountOptions?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
