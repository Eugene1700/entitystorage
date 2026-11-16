# EntityStorage

Библиотека хранения сущностей на EF Core и LINQ to DB. Основная ветка `main` содержит библиотеку и её тесты; разработка миграторов ведётся в `codex/migrators`.

## Платформа и зависимости

Проекты используют .NET 10. Обновлены EF Core до 10.0.14, linq2db.EntityFrameworkCore до 10.7.0 и Z.EntityFramework.Plus.EFCore до 10.105.9. Тесты используют NUnit 5.0.0.

В `main` сохранены `EntityStorage.IClock`, негeneric-класс `EFEntityStorage` и `AddEntityStorage(...)` со встроенным `EfDbContext`. По согласованию служебные даты и `IClock.Now` используют `DateTimeOffset`. Generic API (`EFEntityStorage<TContext>`, `AddEntityStorage<TContext>`) и переименование часов вынесены в `codex/storage-api`. Приложениям-потребителям требуется пересборка под .NET 10 и учёт DateTimeOffset. Обновление системного SDK/runtime отдельно от зависимостей проекта не выполнялось.

EF Plus batch Update использует EF query provider в обоих режимах. Режим Full применяется к чтению через LINQ to DB.

## Сборка и тесты

```powershell
dotnet restore EntityStorage.sln
dotnet build EntityStorage.sln --no-restore
dotnet test EntityStorage.sln --no-restore
```

Обычные тесты используют SQLite. SQL Server integration-тесты без `ENTITYSTORAGE_TEST_SQLSERVER` пропускаются, а не считаются прошедшими.

Для отдельного тестового SQL Server 2022 Developer в Docker:

```powershell
./scripts/Test-SqlServer.ps1
```

Скрипт принимает SQL Server EULA, запускает временный контейнер на случайном localhost-порту и удаляет его после прогона. Каждый тест создаёт и удаляет собственную БД `EntityStorage_Test_<GUID>`. Для внешнего тестового экземпляра задайте `ENTITYSTORAGE_TEST_SQLSERVER` с правами CREATE/DROP DATABASE и выполните:

```powershell
dotnet test EntityStorage.Tests --filter 'TestCategory=SqlServerIntegration'
```

Проверяются commit/rollback TransactionScope после await, тайм-аут `-2` при блокировке Serializable и контрольный случай ReadCommitted. Это не доказательство причины конкретного производственного инцидента.

[Диагностика блокировок SQL Server](docs/diagnostics/sqlserver-blocking.sql) — read-only запросы сессий, ожиданий и индексов.
