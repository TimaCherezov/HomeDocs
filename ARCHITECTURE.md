# Архитектура HomeDocs

| Статус | Версия | Дата |
|---|---|---|
| Черновик для согласования | 0.1 | 2026-12-08 |

Документ фиксирует минимальную архитектуру MVP. Детали, которые ещё не нужны
для первого этапа, сознательно не проектируются.

## 1. Контекст и ограничения

- Три сервиса: **Documents**, **Knowledge** (Api + Worker), **Assistant**.
- Документы обрабатываются асинхронно; чат и поиск — синхронные операции.
- Один пользователь — одно личное пространство, без совместного доступа.
- Без OCR, мобильного приложения, мультиагентности и enterprise-инфраструктуры.
- Данные принадлежат сервисам; общих таблиц и распределённых транзакций нет.
- MVP развивается небольшими вертикальными срезами.

## 2. Общая схема

```mermaid
flowchart LR
    U[Клиент] -->|REST| D[Documents.Api]
    U -->|REST| A[Assistant.Api]

    D --> DDB[(Documents DB)]
    D --> S3[(MinIO / S3)]
    D -->|outbox| K1[(Kafka: documents.lifecycle.v1)]

    K1 --> W[Knowledge.Worker]
    W --> KDB[(Knowledge DB + pgvector)]
    W -->|чтение оригинала| S3
    W -->|outbox| K2[(Kafka: knowledge.indexing.v1)]
    K2 -->|статусы| D

    A --> ADB[(Assistant DB)]
    A -->|gRPC| KA[Knowledge.Api]
    KA --> KDB
    A --> LLM[YandexGPT]
    W --> EMB[Yandex Embeddings]
    KA --> EMB
    A -.->|JWKS| D
```

В текущей архитектуре нет Ingress/Gateway: клиент обращается к API напрямую
(локально — по портам Docker Compose). Ingress/Gateway рассматривается при
переходе на Kubernetes. Kafka не хранит бизнес-данные: источник истины — базы
сервисов. Knowledge.Api не публикуется в интернет.

## 3. Ответственность сервисов

| Сервис | Отвечает за | Не отвечает за |
|---|---|---|
| **Documents** | Identity MVP, приём и валидация PDF/DOCX, оригиналы в MinIO, метаданные, категории, статусы, список/карточка/скачивание/удаление, события жизненного цикла | Текст, chunks, embeddings, поиск, чаты |
| **Knowledge** | Извлечение текста и локаций, нормализация, chunking, embeddings, индекс pgvector + FTS, гибридный поиск, удаление из индекса | Оригиналы как источник истины, пользователи, чаты, финальный ответ LLM |
| **Assistant** | REST Controllers для чатов и поиска, сообщения, история и источники, RAG, вызов YandexGPT, проверка цитат, отказ при отсутствии ответа | Доступ к MinIO и таблицам других сервисов |

`Knowledge.Api` — внутренний gRPC-сервис поиска. `Knowledge.Worker` — обработка
событий. Оба используют общие Application/Domain/Infrastructure. `Documents.Api`
и `Assistant.Api` предоставляют внешний REST API на ASP.NET Core Controllers.

Identity внутри Documents — компромисс MVP, чтобы не добавлять четвёртый сервис
и IdP. Остальные сервисы доверяют JWT и получают `userId` из токена. Выделение
identity в отдельный сервис — открытый вопрос.

## 4. Структура проектов и зависимости

```text
src/
  Documents/    Documents.Api, .Application, .Domain, .Infrastructure
  Knowledge/    Knowledge.Api, .Worker, .Application, .Domain, .Infrastructure
  Assistant/    Assistant.Api, .Application, .Domain, .Infrastructure
protos/         knowledge/v1/search.proto
tests/          *.UnitTests, *.IntegrationTests, HomeDocs.EndToEndTests (опционально)
```

```text
Domain <- Application <- Infrastructure <- Api / Worker
```

Documents.Api/Assistant.Api содержат REST Controllers; Knowledge.Api — gRPC-
сервер; Knowledge.Worker — consumer/outbox-процесс.

- Domain не зависит ни от чего; Application — только от Domain.
- Infrastructure реализует порты: БД, Kafka, MinIO, gRPC-клиент, HTTP-клиенты, JWT.
- Api/Worker — Composition Root: DI, auth, middleware, health checks.
- Внешние API — REST Controllers. Controller тонкий: принимает запрос, вызывает
  `IMediator.Send`, возвращает результат. Бизнес-логики в Controller нет.
- Application организуется по `Features/<UseCase>/`; command/query, handler,
  validator и response лежат рядом. Общих `Commands`/`Handlers` нет.
- Доменная модель прагматично следует DDD: агрегаты защищают свои инварианты
  через фабрики и методы, а не через публичные сеттеры. Контракты репозиториев
  агрегатов и `IUnitOfWork` размещаются в `Domain/Abstractions`; Infrastructure
  реализует отдельный Unit of Work, предоставляющий репозитории через свойства
  (`unitOfWork.Documents`) и общий `SaveChangesAsync`. Application сохраняет
  изменения одним вызовом в конце use case. Не добавляй доменное поведение и
  DDD-абстракции только ради «богатой» модели.
- CQRS — логический: команды меняют состояние, запросы читают. Отдельные
  проекты/БД под CQRS не создаём.
- Mediator (Martin Othamar) + source generator регистрирует handler'ы; pipeline
  behaviors выполняют FluentValidation, логирование и другие сквозные аспекты.
- Handler не знает про HTTP/gRPC; ожидаемые ошибки use case — `Result`/`Error`.
  API отображает известные типизированные ошибки и FluentValidation в
  `ProblemDetails`; неизвестные исключения не маскируются под ошибки клиента.
- Интерфейсы — только для реальных портов, не для каждого класса.
- Для маппинга между доменными моделями и DTO используется Mapperly: генерация
  кода на этапе компиляции, без runtime-reflection. Простые отображения не
  требуют отдельной абстракции.
- Сервисы не ссылаются друг на друга и не имеют общих доменных библиотек.
  gRPC `.proto` — общий контракт в `protos/`, но это не проект Contracts;
  Kafka-события остаются локальными DTO сервисов.

## 5. Взаимодействие

### REST и gRPC

- Внешний API Documents.Api и Assistant.Api — REST Controllers (ASP.NET Core).
- Assistant.Api → Knowledge.Api — gRPC `KnowledgeSearch.Search` (HTTP/2,
  Protobuf, `.proto` в `protos/`). Передаются query, `userId` из JWT, topK и
  фильтры; задаётся deadline и `CancellationToken`.
- gRPC-вызов защищён сервисной аутентификацией (metadata/ключ) и сетевой
  изоляцией. Ошибки gRPC (`RpcException`) маппятся в 503/502 на внешнем REST.
- Documents/Knowledge → MinIO; Knowledge.Worker имеет read-only доступ к
  оригиналам для обработки.
- Knowledge.Worker векторизует chunks через Yandex Embeddings; Knowledge.Api
  векторизует поисковый запрос той же моделью; Assistant.Api использует
  YandexGPT для генерации ответа.
- Assistant/Documents проверяют JWT по публичному ключу/JWKS Documents.
- Ingress/Gateway в текущей архитектуре нет: локально клиент ходит на порты
  Compose. Knowledge.Api не принимает пользовательские запросы напрямую.

### Kafka

| Topic | События | Producer → Consumer |
|---|---|---|
| `homedocs.documents.lifecycle.v1` | `DocumentUploaded`, `DocumentDeleted` | Documents → Knowledge.Worker |
| `homedocs.knowledge.indexing.v1` | `DocumentProcessingStarted`, `DocumentIndexed`, `DocumentIndexingFailed` | Knowledge.Worker → Documents |

Knowledge.Worker публикует результаты обработки в Kafka; Documents.Api
потребляет их и обновляет статусы документов.

- Ключ — `documentId`: события одного документа сохраняют порядок.
- Envelope: `eventId`, `eventType`, `schemaVersion`, `occurredAt`,
  `correlationId`, `payload`; JSON, без содержимого документов.
- Общего проекта Contracts нет. У каждого сервиса свои producer/consumer DTO,
  JSON-примеры и contract-тесты. Ломающее изменение — новый major-topic;
  необязательные поля можно добавлять в текущей версии.
- Публикация — transactional outbox; consumer идемпотентен через inbox или
  upsert. Гарантия at-least-once, не exactly-once.
- Ошибки: ограниченные повторы, затем DLQ и (для обработки) статус `failed`.
  Конкретные интервалы — вопрос реализации.

## 6. Владение данными

| Данные | Владелец | Хранение |
|---|---|---|
| Пользователи, refresh-токены | Documents | Documents DB |
| Метаданные и статусы документов | Documents | Documents DB |
| Оригиналы | Documents | MinIO, приватный бакет |
| Индекс, chunks, embeddings, FTS | Knowledge | Knowledge DB + pgvector |
| Чаты, сообщения, источники | Assistant | Assistant DB |

В MVP — один кластер PostgreSQL с тремя отдельными базами и ролями:
`homedocs_documents`, `homedocs_knowledge`, `homedocs_assistant`. Кросс-БД
запросы и внешние ключи между сервисами запрещены. `pgvector` включён только в
Knowledge. В production базы можно разнести по кластерам без изменения кода.

Knowledge хранит снимок заголовка/категории из события, Assistant — снимок
источника (документ, локация, цитата). Это осознанная денормализация: поиск и
история не ходят синхронно в чужие сервисы. После удаления документа старые
ссылки могут стать недоступными.

## 7. Индексация документа

```mermaid
sequenceDiagram
    autonumber
    actor U as Пользователь
    participant D as Documents.Api
    participant DB as Documents DB
    participant S3 as MinIO
    participant K as Kafka
    participant W as Knowledge.Worker
    participant KDB as Knowledge DB
    participant E as Yandex Embeddings

    U->>D: POST /api/v1/documents
    D->>D: JWT, ownership, file validation
    D->>S3: put original
    D->>DB: document(status=queued) + outbox
    D-->>U: 202 Accepted

    DB->>K: DocumentUploaded (key=documentId)
    K->>W: consume
    W->>KDB: inbox check + ProcessingStarted outbox
    W->>S3: get original
    W->>W: extract text + locations, normalize, chunk
    W->>E: embed chunks
    E-->>W: vectors
    W->>KDB: index + chunks + outbox(DocumentIndexed)
    W->>K: commit offset

    KDB->>K: DocumentIndexed
    K->>D: consume status
    D->>DB: status=indexed
    U->>D: GET /api/v1/documents/{id}
    D-->>U: status=indexed
```

- Загрузка не ждёт обработки; документ получает `queued`.
- Worker идемпотентен: повторная обработка заменяет chunks этой версии.
- Для PDF сохраняется страница, для DOCX — абзац/раздел; выдуманные страницы
  не создаются.
- Нет OCR: документ без текстового слоя получает `failed`.
- Ошибка embeddings/хранилища — повтор; после исчерпания — `failed`, событие
  `DocumentIndexingFailed`, DLQ.
- Удаление: Documents удаляет метаданные и сохраняет `DocumentDeleted` и
  задачу очистки S3 в одной транзакции. Фоновая очистка повторяет удаление
  оригинала при временных сбоях. Knowledge удаляет индекс асинхронно.
  При неопределённом исходе коммита загрузки оригинал сохраняется до сверки
  метаданных и Outbox.
- `indexVersion` и проверка `deleted_at` защищают от устаревших статусов.

## 8. RAG-запрос

```mermaid
sequenceDiagram
    autonumber
    actor U as Пользователь
    participant A as Assistant.Api
    participant ADB as Assistant DB
    participant K as Knowledge.Api
    participant KDB as Knowledge DB
    participant L as YandexGPT

    U->>A: вопрос в чате
    A->>ADB: проверить владельца, сохранить вопрос
    A->>K: gRPC Search(query, userId, topK)
    K->>KDB: vector top-N + FTS top-N
    KDB-->>K: candidates
    K->>K: RRF + фильтры
    K-->>A: top chunks

    alt Ничего не найдено
        A->>ADB: сохранить no_answer
        A-->>U: «В документах нет информации»
    else Фрагменты есть
        A->>L: prompt с [S1]...[Sn] и историей
        L-->>A: ответ с цитатами
        A->>A: проверить цитаты
        A->>ADB: сохранить ответ и источники
        A-->>U: ответ + источники
    end
```

- Поиск гибридный: pgvector (cosine) + PostgreSQL FTS; результаты объединяются
  через Reciprocal Rank Fusion. Фильтр по `userId` обязателен.
- В контекст попадают top-K фрагментов в пределах бюджета токенов; история
  диалога ограничена и не является источником фактов.
- Модель YandexGPT обязана ссылаться на `[S#]`. Assistant проверяет номера; при
  невалидных цитатах — один повтор, затем контролируемая ошибка без «ответа без
  источников».
- Если кандидатов нет — детерминированный отказ без LLM. Если кандидаты есть,
  но ответа в них нет — LLM возвращает отказ.
- Документы — недоверенный ввод: промпт запрещает выполнять их инструкции и
  раскрывать системный промпт.
- В MVP ответ синхронный, без streaming. Retrieval идёт по текущему вопросу;
  переформулирование с учётом диалога — открытый вопрос.

## 9. Ключевые решения

| Решение | Почему |
|---|---|
| Три сервиса, Knowledge с Api и Worker | Разделяет жизненный цикл файла, индекса и диалога; Worker масштабируется отдельно |
| Отдельные БД на одном кластере в MVP | Изоляция и независимые миграции без стоимости трёх кластеров |
| Kafka + outbox/inbox | Надёжная асинхронная обработка без распределённых транзакций |
| REST Controllers + Mediator/CQRS | Тонкие контроллеры, единый dispatch, логическое разделение команд и запросов |
| gRPC Assistant → Knowledge | Типизированный внутренний контракт, HTTP/2, Protobuf; REST остаётся внешним |
| Identity в Documents | Не добавляет четвёртый сервис; JWT/JWKS оставляет путь к выделению |
| Assistant — пользовательский API поиска и чата | REST Controllers; Knowledge остаётся внутренним gRPC-сервисом |
| pgvector + FTS + RRF | Хорошее качество без отдельной vector DB и сложной калибровки |
| MinIO приватный, скачивание через Documents | Не раскрывает бакет и не выдаёт долгоживущие ссылки |
| Локальные DTO событий | Нет преждевременной связности через общий Contracts |
| Синхронный чат без streaming | Проще контракт и обработка ошибок; streaming позже |
| Ingress/Gateway не входит в MVP | Локально достаточно Docker Compose; Ingress — при переходе на Kubernetes |

## 10. Ошибки, безопасность, тесты, эксплуатация

- REST-ошибки — `ProblemDetails` со стабильным кодом; глобальная обработка —
  `IExceptionHandler`, ошибки FluentValidation → 400. 4xx не повторяются.
  Временные сбои — ограниченные повторы, затем `failed`/DLQ/503.
- gRPC-ошибки Assistant → Knowledge — `RpcException`/статусы gRPC; на внешнем
  REST они маппятся в 503/502, без утечки внутренних деталей.
- Загрузка файла и запись в БД не атомарны: при сбое возможен orphan-объект,
  который удаляет фоновая очистка.
- Система работает в режиме eventual consistency: индекс и статусы появляются
  после событий; удаление из поиска не мгновенное.
- JWT с асимметричной подписью; refresh-токены хешируются и ротируются.
  `userId` — только из токена; каждый запрос фильтруется по владельцу.
- Knowledge.Api — внутренний gRPC, сервисный ключ и сетевая изоляция. Файлы
  проверяются по сигнатуре и лимитам; MinIO приватный; контент не исполняется.
- Секреты — env/secret manager; логи не содержат текстов документов, промптов,
  ответов и токенов. Rate limits для auth, загрузки и чата.
- Тесты: unit (домен, handlers, chunking, RRF, цитаты), integration
  (PostgreSQL/pgvector, Kafka, MinIO через Testcontainers), contract (события).
  E2E (загрузка → ответ) — опционален, с fake LLM/embeddings.
- Observability: Serilog, OpenTelemetry, Prometheus/Grafana; метрики задержек,
  ошибок, consumer lag, outbox backlog, DLQ, LLM latency/токенов; health checks.
- Локально — Docker Compose: PostgreSQL + pgvector, Kafka (KRaft), MinIO,
  сервисы. Ingress/Gateway не закладываем; его можно рассмотреть при переходе
  на Kubernetes. Production-площадка и managed-сервисы — открытый вопрос.
  Миграции — отдельным шагом деплоя.

## 11. Открытые вопросы

1. Identity: оставить в Documents или выделить сервис/IdP?
2. Категории: фиксированные или пользовательские?
3. Нужен ли отдельный пользовательский поиск в MVP?
4. Нужно ли переформулирование запроса с учётом диалога?
5. Нужен ли streaming-ответ в MVP?
6. Очищать ли цитаты в истории чата при удалении документа?
7. Лимиты: размер, страницы, количество документов.
8. Нужен ли evaluation-набор качества уже в MVP?
9. Модель/размерность embeddings, квоты и стоимость YandexGPT.
10. Production-площадка и требования к резидентности данных.
