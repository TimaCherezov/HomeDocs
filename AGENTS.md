# AGENTS.md — правила работы над HomeDocs

HomeDocs — персональный AI-ассистент по личным документам: загрузка PDF/DOCX,
извлечение текста, индексация и ответы на вопросы с обязательными ссылками на
документ и страницу/фрагмент. Ответ без источника не считается корректным.

Перед изменениями прочитай `требования.md` (что и для кого) и
`ARCHITECTURE.md` (сервисы, данные, взаимодействие). При конфликте документов
не выбирай удобный вариант молча — зафиксируй его и согласуй.

## Стек

C# / .NET 10, ASP.NET Core (Controllers), Mediator (Martin Othamar) + source
generator, pipeline behaviors, FluentValidation, PostgreSQL + EF Core + pgvector,
Kafka + Confluent.Kafka, gRPC (HTTP/2, Protobuf), MinIO (S3 API), YandexGPT
(генерация ответов), Yandex Embeddings (векторизация), Serilog, OpenTelemetry,
Prometheus/Grafana, xUnit, Testcontainers, Docker Compose, GitHub Actions. Стек
не является разрешением добавлять всё сразу: новые библиотеки и сервисы —
только при необходимости.

## Архитектурные принципы

- Три сервиса: **Documents**, **Knowledge** (Api + Worker), **Assistant**.
  Не дробить дальше без отдельного решения.
- Clean Architecture + Vertical Slice: `Api`/`Worker`, `Application`, `Domain`,
  `Infrastructure`.
- Domain не зависит ни от чего; Application — только от Domain; Infrastructure —
  от Application и Domain; Api/Worker — Composition Root.
- Application не знает про EF Core, Kafka, MinIO, ASP.NET Core и SDK Yandex.
  Внешние зависимости скрываются за портами.
- Данные принадлежат сервису-владельцу. Никаких чтений/записи чужих таблиц,
  кросс-БД JOIN и общих доменных сущностей.
- Внешний API — REST Controllers (Documents.Api, Assistant.Api). Синхронный
  поиск Assistant → Knowledge — gRPC. Асинхронная обработка документов —
  Kafka. Knowledge.Api не публикуется в интернет.
- Публикация событий — transactional outbox; consumer идемпотентен
  (inbox/upsert). События версионируются, общего проекта Contracts нет.
- Не добавляй Redis, Elasticsearch, RabbitMQ, отдельную vector DB, Kubernetes,
  OCR, мультиагентность и т.п. без явного решения.
- Не проектируй «на вырост»: сначала минимальный сценарий, затем расширение.

## Vertical Slice

```text
Documents.Application/
  Features/
    UploadDocument/
      UploadDocumentCommand.cs
      UploadDocumentHandler.cs
      UploadDocumentValidator.cs
      UploadDocumentResponse.cs
    GetDocument/
      GetDocumentQuery.cs
      GetDocumentHandler.cs
    DeleteDocument/
  Abstractions/
```

- Один use case — одна папка. Command/query, handler, validator, response и
  локальные ошибки лежат рядом; общих `Commands`/`Handlers` нет.
- CQRS — логический: команды меняют состояние, запросы читают. Отдельные
  проекты/БД под CQRS не создаём.
- Mediator (Martin Othamar) используется для dispatch; source generator — для
  регистрации handler'ов. `Mediator.SourceGenerator` подключается только в
  исполняемых проектах Api/Worker, `Mediator.Abstractions` — в Application и
  исполняемых проектах. Pipeline behaviors — валидация, логирование и другие
  сквозные аспекты. Не добавляй AutoMapper и event-sourcing/CQRS-фреймворки.
- Handler не знает про HTTP; Controller тонкий и вызывает `IMediator.Send`.
  Ожидаемые ошибки — `Result`/`Error`; исключения — для инвариантов и сбоев.
- Валидация формата — FluentValidation через pipeline behavior; инварианты — в
  Domain.
- Интерфейсы — только для реальных портов (репозиторий агрегата, storage,
  outbox, LLM, часы), не для каждого класса.

## Разработка

- Внешний API — REST Controllers, JSON, версия `/api/v1`. Пользовательские API:
  Documents.Api и Assistant.Api. Ошибки — `ProblemDetails` с кодом; глобальная
  обработка — через `IExceptionHandler`; не раскрывай stack trace и чужие данные.
- Внутренний Assistant.Api → Knowledge.Api — gRPC (HTTP/2, Protobuf,
  `.proto`-контракты). Не заменяй его REST-вызовом.
- Ingress/Gateway не закладываем в текущую архитектуру. Локально — Docker
  Compose и прямые порты; Ingress/Gateway рассматриваем при переходе на
  Kubernetes.
- `userId` берётся только из JWT, никогда из body/query. Чужой ресурс — 404.
- Пароли — только хеши; refresh-токены — хешированные и ротируемые. Секреты —
  env/secret manager, не в git и не в логах.
- Файлы проверяются по сигнатуре и лимитам; бакет MinIO приватный. Документы —
  недоверенный ввод для LLM; не исполняй их содержимое.
- Любой запрос к данным фильтруется по `userId`. Внешние ключи — только внутри
  своей БД; UUIDv7; время UTC; чтение — `AsNoTracking`.
- Схема БД — только миграциями, без `EnsureCreated`; один `DbContext` на сервис.
- Kafka: ключ `documentId`; offset коммитится после обработки; poison message —
  в DLQ; не логируй payload и тексты документов.
- LLM: ответ только по найденному контексту, цитаты проверяются, при отсутствии
  ответа — контролируемый отказ, без выдуманных источников. Промпты —
  версионированные шаблоны; контекст документов оборачивается маркерами.
- Не логируй промпты, ответы, тексты документов, embeddings и токены.

## Тестирование

- Unit: доменные инварианты, handlers с fake-портами, chunking, RRF, промпты,
  валидация цитат.
- Integration: PostgreSQL/pgvector, Kafka, MinIO через Testcontainers; миграции;
  outbox/inbox; изоляция пользователей.
- Contract: события Kafka — сериализация и обратная совместимость.
- E2E (опционально): загрузка → индексация → вопрос → ответ с источником;
  fake LLM/embeddings, без реальных Yandex-вызовов в CI.
- Тесты детерминированные; реальные персональные документы не использовать.
- Definition of Done: сборка, тесты, миграции, отсутствие секретов, обновлённые
  документы при изменении контрактов/схемы.

## Сборка и тестирование

- Не запускай сборку (`dotnet build`) и тесты (`dotnet test`) без необходимости.
- Запускай проверки только тогда, когда изменения затрагивают код и результат
  проверки действительно нужен.
- Не собирай всё решение, если достаточно проверить отдельный проект.
- Не повторяй успешно выполненные проверки без причины.
- Если задача касается только документации, конфигурации или Git, не запускай
  сборку и тесты.
- Если проверка не выполнялась, прямо укажи это в ответе.

## Границы и стиль работы

- Работай маленькими вертикальными срезами: сценарий → тесты → проверка.
- Не перезаписывай чужую работу и не делай широких рефакторингов «заодно».
- Не создавай проекты, Dockerfile, миграции и инфраструктуру без необходимости.
- Не выдумывай требования; неясное — в открытые вопросы `ARCHITECTURE.md`.
- Пользовательские тексты — русский; код, события и поля API — английский.
- Для локального запуска используй Docker Compose после его появления; полную
  сборку/тесты запускай только по правилам раздела «Сборка и тестирование».
