# Исправление ошибки TypeScript с `global`

## Проблема
В файлах тестов VSCode подсвечивал ошибку:
```
Cannot find name 'global'.
```

## Причина
В браузерном окружении (jsdom) и современном TypeScript используется `globalThis` вместо `global`. 
Переменная `global` доступна только в Node.js окружении, а `globalThis` — универсальная ссылка на глобальный объект, работающая везде:
- В браузере: `globalThis === window`
- В Node.js: `globalThis === global`
- В Worker: `globalThis === self`

## Решение
Заменили все вхождения `global.fetch` на `globalThis.fetch` в тестовых файлах:
- `src/test/AuthService.test.ts`
- `src/test/AuthFlow.test.ts`
- `src/test/setup.ts`

### Изменения в коде

**До:**
```typescript
global.fetch = vi.fn().mockResolvedValueOnce({ ... });
expect(global.fetch).toHaveBeenCalledWith(...);
```

**После:**
```typescript
globalThis.fetch = vi.fn().mockResolvedValueOnce({ ... });
expect(globalThis.fetch).toHaveBeenCalledWith(...);
```

### Команда для замены
```bash
sed -i '' 's/global\.fetch/globalThis.fetch/g' src/test/AuthService.test.ts src/test/AuthFlow.test.ts
```

## Результат
✅ Ошибки TypeScript исчезли
✅ Все 22 теста по-прежнему проходят успешно
✅ Код более универсален и современен

## Дополнительная информация

### globalThis поддержка
- ✅ Node.js 12+
- ✅ Chrome 71+
- ✅ Firefox 65+
- ✅ Safari 12.1+
- ✅ Edge 79+

### Альтернативные решения (не использовались)
1. Добавить `@types/node` - но это добавит лишние зависимости для браузерного кода
2. Добавить `declare global { var fetch: ... }` - но это создаст конфликт типов
3. Использовать `(global as any).fetch` - но это отключает проверку типов

### Рекомендация
При работе с тестами в Vitest/Jest с jsdom всегда используйте `globalThis` для доступа к глобальным объектам вместо `global`.
