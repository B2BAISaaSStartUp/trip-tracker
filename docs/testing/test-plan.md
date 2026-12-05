# Тест-план

Документ описує рівні тестування TripTracker, інструменти, критерії, запуск тестів і тест-кейси Спринту 1. Він призначений для викладача, розробників і тих, хто перевіряє результат.

Станом на 01.12.2026.

## Обсяг

Автоматичні тести перевіряють серверні модулі, частину Api, веб-клієнт і мобільний застосунок. Вони не потребують PostgreSQL, MinIO, Docker чи секретів. Інтеграційних тестів із справжньою базою й сховищем, наскрізних, навантажувальних тестів і перевірок доступності немає.

## Рівні тестування

| Рівень | Що перевіряє | Як |
| --- | --- | --- |
| Домен | Перевірку даних і правила сутностей | Модульні тести без залежностей |
| Застосунок | Сценарії та права доступу в сервісах модулів | Справжній сервіс із написаними вручну підробками; репозиторії в пам'яті або EF Core InMemory |
| Збереження даних | Схеми, назви таблиць, індекси, перетворення запитів, конфлікти запису | EF Core InMemory та модель провайдера Npgsql без з'єднання |
| Реєстрація та конфігурація | Обов'язкові параметри та реєстрацію сервісів | Побудова контейнера залежностей |
| Архітектура | Посилання між проєктами й публічні типи | Перевірки через reflection у кожному модулі та у веб-клієнті |
| Api | Адаптери, контролери, чотири хуки видалення, атрибути авторизації, відповіді про помилки, CORS, `/health` і застосування міграцій | Тести класів із підробками та `TestServer` у пам'яті, без бази й мережі |
| Веб-клієнт | Клієнт API, сеанс, сторінки входу, списку подорожей, подорожі та гостя за посиланням, компонент карти, виклики JS interop і політика referrer у стартовій сторінці | xUnit і bUnit із підробками |
| Мобільний застосунок | HTTP-клієнт, буфер точок, екрани списку та деталей подорожі | Модульні та віджет-тести |
| Ручні перевірки | Сценарії, яких не покривають тести | Тест-кейси нижче |

EF Core InMemory не повідомляє про повторний унікальний ключ так, як PostgreSQL. Тому, наприклад, тест Profile штучно створює цю помилку. Поведінку конкурентних записів у справжній базі ці тести не доводять.

## Інструменти

| Частина | Інструменти |
| --- | --- |
| Сервер | xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, EF Core InMemory 9.0.4 |
| Веб-клієнт | xUnit, bUnit 2.15.2 |
| Мобільний застосунок | `flutter_test`, `sqflite_common_ffi`, `MockClient` із пакета `http`, `flutter analyze` |
| Покриття .NET | Вбудований збирач Code Coverage з Microsoft.NET.Test.Sdk; поріг у CI перевіряє скрипт check_coverage.py (Python 3); для перегляду звітів — ReportGenerator |

Лабораторна робота № 1 та інструкція називали також Moq, NetArchTest, Playwright та Appium. У репозиторії їх не використано: замість Moq написано власні підробки, а замість NetArchTest — власні перевірки меж (див. [ADR-0002](../architecture/adr/0002-module-boundaries.md)).

## Критерії

Зміну можна зливати в `main`, коли:

- пройшли обов'язкові перевірки CI та отримано щонайменше одне схвалення;
- до pull request зібрано й протестовано зачеплені рішення локально;
- нова логіка має тести: за інструкцією до лабораторної роботи № 4, без тесту вона не проходить рев'ю;
- нові тести проходять на Linux, де працює CI, без бази даних, Docker і секретів.

Ціль покриття — не менше 70% серверного коду модульними тестами (NFR-19). CI вимірює покриття рядків сервера й не проходить, якщо воно нижче (див. [поріг покриття](#поріг-покриття)).

Назви серверних тестів мають вигляд `<Що>_<Умова>_<Результат>`.

## Запуск тестів

Команди виконуються з кореня репозиторію. Потрібен .NET SDK 9.

### Сервер і веб-клієнт

```bash
dotnet test src/server/TripTracker.Server/TripTracker.Server.sln
dotnet test src/web/TripTracker.Web.sln
```

### Мобільний застосунок

Потрібен Flutter SDK; деталі — в [README застосунку](../../src/mobile/trip_tracker_app/README.md).

```bash
cd src/mobile/trip_tracker_app
flutter pub get
flutter analyze
flutter test
```

### Покриття .NET

Тестові проєкти не мають пакета Coverlet, тому використовується вбудований збирач. Спочатку зберіть дані:

```bash
dotnet test src/server/TripTracker.Server/TripTracker.Server.sln --collect "Code Coverage;Format=cobertura" --results-directory TestResults/server
dotnet test src/web/TripTracker.Web.sln --collect "Code Coverage;Format=cobertura" --results-directory TestResults/web
```

Загальний відсоток у самому XML-файлі враховує також тестові та сторонні збірки, тому не підходить для NFR-19. Щоб лишити тільки код проєкту, встановіть ReportGenerator у локальну папку та побудуйте звіти з фільтром збірок:

```bash
dotnet tool install dotnet-reportgenerator-globaltool --tool-path TestResults/tools
./TestResults/tools/reportgenerator "-reports:TestResults/server/**/*.cobertura.xml" "-targetdir:TestResults/report-server" "-reporttypes:Html;TextSummary" "-assemblyfilters:+TripTracker.*;-TripTracker.*.Tests"
./TestResults/tools/reportgenerator "-reports:TestResults/web/**/*.cobertura.xml" "-targetdir:TestResults/report-web" "-reporttypes:Html;TextSummary" "-assemblyfilters:+TripTracker.Web"
```

Підсумок буде у файлі `Summary.txt`, докладний звіт — в `index.html` у відповідній папці. Папку `TestResults/` не додають у Git. Якщо в ній лишилися дані попередніх запусків, видаліть її перед новим вимірюванням. Команди перевірено в Git Bash на Windows із ReportGenerator 5.6.1. Звіт за цими командами враховує й згенеровані міграції; число, яке перевіряє CI, дають команди з розділу [Поріг покриття](#поріг-покриття).

## Запуск у CI

[Конвеєр CI](../../.github/workflows/ci.yml) запускається для кожного pull request у `main`, кожного push у `main` і вручну. Він працює на Ubuntu.

| Завдання | Кроки |
| --- | --- |
| `server` | Відновлення пакетів, збирання Release, тести серверного рішення зі збором покриття, перевірка порога покриття; SDK .NET 9 |
| `web` | Відновлення пакетів, збирання Release і тести рішення веб-клієнта; SDK .NET 9; покриття не збирається |
| `mobile` | Стабільний Flutter, системна бібліотека SQLite, `flutter pub get`, `flutter analyze`, `flutter test` |

Результати тестів і звіти покриття `server` зберігаються як артефакт на 7 днів після кожного запуску, крім скасованого; результати тестів `web` — лише якщо тести не пройшли.

### Поріг покриття

Крок `Check line coverage` запускає [check_coverage.py](../../.github/scripts/check_coverage.py). Скрипт об'єднує всі звіти Cobertura рядок за рядком і рахує унікальні рядки серверних збірок. Тестові та сторонні збірки й згенеровані міграції EF Core виключено [налаштуваннями збирача](../../tests/coverage.runsettings). Поріг 70% задано в скрипті (`MINIMUM_LINE_COVERAGE`). Відсоток і таблицю по збірках видно в журналі кроку й у підсумку запуску.

Той самий підрахунок локально (з кореня репозиторію; потрібен Python 3, у Linux і macOS команда `python3`; перед повторним запуском видаліть `TestResults/coverage`):

```bash
dotnet test src/server/TripTracker.Server/TripTracker.Server.sln --configuration Release --collect "Code Coverage;Format=cobertura" --settings tests/coverage.runsettings --results-directory TestResults/coverage
python .github/scripts/check_coverage.py TestResults/coverage
```

| Локальний запуск 06.12.2026 (Windows, .NET SDK 9.0.321), 1050 тестів | Покриття рядків |
| --- | --- |
| Release, як у CI | 88,6% (2930 із 3306) |
| Debug | 88,1% (3645 із 4136) |
| Release разом із міграціями, для порівняння | 75,9% (3500 із 4611) |

У запуску CI чернетки pull request TT-42 на Ubuntu об'єднаний звіт містив ті самі 2930 із 3306 рядків.

## Результати

Локальний запуск 01.12.2026 в чистій копії відстежуваних файлів (Windows, .NET SDK 9.0.321). Один тестовий метод із кількома наборами даних (`[Theory]`) рахується як кілька тестів, тому тестів більше, ніж методів.

| Проєкт | Тестів пройдено | Не пройдено |
| --- | --- | --- |
| Identity | 154 | 0 |
| Trips | 117 | 0 |
| Profile | 117 | 0 |
| Photos | 98 | 0 |
| Api | 94 | 0 |
| Tracking | 39 | 0 |
| Markers | 35 | 0 |
| Administration | 25 | 0 |
| **Сервер разом** | **679** | **0** |
| Веб-клієнт | 90 | 0 |

Мобільний застосунок має 17 тестових методів. Локально для цього плану їх не запускали.

### Покриття

Вимірювання 01.12.2026. Враховано лише збірки TripTracker без тестових.

| Частина | Рядки | Гілки |
| --- | --- | --- |
| **Сервер** | **78,7%** | 73,1% |
| Веб-клієнт | 80,4% | 79,2% |

Покриття рядків за серверними збірками:

| Збірка | Покриття |
| --- | --- |
| Administration | 100% |
| Markers | 96,4% |
| Profile | 95,7% |
| Trips | 94,7% |
| Tracking | 92,8% |
| Identity | 92,6% |
| Photos | 86,6% |
| SharedKernel | 44,9% |
| Framework | 38,6% |
| Api | 27,9% |

Ціль NFR-19 досягнуто в цьому вимірюванні. Водночас середнє значення приховувало низьке покриття вхідної частини: контролери Auth, Trips, фото, маршруту й позначок, усі чотири хуки та `Program` мали 0%. Покриття мобільного застосунку не вимірювали.

### Після TT-38

Локальний запуск 05.12.2026 на гілці TT-38 (Windows, .NET SDK 9.0.321). Інші таблиці розділу «Результати» лишаються запуском 01.12.2026.

| Проєкт | Тестів пройдено | Не пройдено |
| --- | --- | --- |
| Api | 319 | 0 |
| Identity | 180 | 0 |
| Trips | 140 | 0 |
| Profile | 121 | 0 |
| Photos | 112 | 0 |
| Tracking | 87 | 0 |
| Markers | 66 | 0 |
| Administration | 25 | 0 |
| **Сервер разом** | **1050** | **0** |

Покриття рядків зібрано вбудованим збирачем. Відсоток підраховано з XML Cobertura без ReportGenerator, тому звіт ReportGenerator може трохи відрізнятися.

| Частина | До тестів TT-38 | Після |
| --- | --- | --- |
| Api | 48,0% (239 із 498) | 88,4% (440 із 498) |
| Сервер разом | не вимірювали | 77,3% (4223 із 5465) |

В Api контролери, хуки й адаптери покриті за рядками повністю; непокритими лишилися переважно `Program.cs` і справжні підключення перевірок `/health`. У цьому вимірюванні згенеровані міграції входять у покриття сервера; без них воно становить 88,1%. З TT-42 поріг CI рахують без них.

## Обов'язкові тести модулів

Інструкція до лабораторної роботи № 4 визначає мінімальні перевірки кожного модуля.

| Модуль | Вимога інструкції | Тести |
| --- | --- | --- |
| Trips | Власник бачить приватну подорож, інші — ні | `Owner_CanAccessPrivateTrip`, `OtherUser_CannotSeePrivateTrip_AndGetsNotFound` |
| Trips | Гість із правильним токеном бачить подорож «за посиланням» | `Guest_WithCorrectToken_CanReadByLinkTrip` |
| Trips | Дата кінця не раніше дати початку | `Create_WithEndBeforeStart_IsRejected` |
| Identity | Правило пароля: короткий, без цифри, без літери, коректний (зокрема лише з великих літер і цифр) | `Register_WithWeakPassword_ReturnsValidationError`, `Register_WithALetterAndADigit_IsAccepted`, `Register_CreatesUserAccount_AndIssuesTokens` |
| Identity | Токен, виданий до блокування, не діє й після розблокування | `Token_IssuedBeforeABlock_StaysRejectedAfterTheUnblock`, `Token_WithoutTheStampClaim_IsRejected` |
| Identity | NUL у пошті й імені дає 400, а не 500 | `Register_WithANulCharacter_ReturnsValidationError`, `Login_WithANulCharacterInTheEmail_ReturnsUnauthorized` |
| Photos | Відхилення неправильного формату або завеликого файла | `Upload_OfATextFile_IsRejectedAsUnsupported`, `Upload_LargerThanTheLimit_ByDeclaredLength_IsRejected`, `Upload_LargerThanTheLimit_EvenWhenTheDeclaredLengthLies_IsRejected` |
| Photos | Збереження в тестовому сховищі | `Upload_Jpeg_StoresTheOriginalAndAThumbnail` |
| Photos | Фото з позначкою іншої подорожі або невідомою відхиляється при завантаженні й призначенні; відв'язування не потребує перевірки; адаптер і відсутність циклу залежностей | `Upload_ToAMarkerOfAnotherTrip_IsRefused_AndStoresNothing`, `AssignMarker_ToAnUnknownMarker_IsRefused_AndKeepsThePhotoWhereItWas`, `MarkersMarkerCheckTests` |
| Tracking | Повторно надіслана точка не зберігається вдруге | `Upload_ResentPoint_IsNotStoredTwice` |
| Markers | Позначка без назви не створюється | `Create_WithoutTitle_IsRejectedAndNothingIsStored` |
| Profile | Задовге ім'я відхиляється | Довжину імені перевіряє Identity: `ChangeOwn_WithATooLongName_IsAValidationError_AndKeepsTheOldName`. Profile передає цю помилку далі: `Update_WhenTheAccountRejectsTheName_PassesTheErrorOn_AndKeepsTheOldBio` |
| Administration | Приховування подорожі викликає модуль Trips через мок-об'єкт | `HideTrip_HidesThatTripOnly` із власною підробкою замість мока |
| Архітектура | Модулі не залежать один від одного та від Api; видно лише контракти й клас реєстрації | `ModuleBoundaryTests` у кожному з семи модулів; Administration дозволено Identity і Trips |

## Тест-кейси Спринту 1

За планом із лабораторної роботи № 3 Спринт 1 охоплює FR-01, FR-02, FR-06 – FR-09 та NFR-09 – NFR-11 і NFR-19.

Позначення результату:

- **Пройдено (авто)** — названі автотести пройшли 01.12.2026. Вони перевіряють названий шар, а не весь сценарій через клієнт, API та базу.
- **Не виконано** — потрібна ручна перевірка, яку не проводили. Сценаріям із даними потрібні таблиці, а міграцій у репозиторії немає.
- **Неможливо** — функції ще немає.

### Облікові записи

| ID | Вимога | Кроки та дані | Очікуваний результат | Перевірка | Результат |
| --- | --- | --- | --- | --- | --- |
| TC-01 | FR-01 | Зареєструвати нову пошту з ім'ям і правильним паролем | Обліковий запис створено, видано токени | `Register_CreatesUserAccount_AndIssuesTokens`, `Register_Created_ReturnsValueFromRegisterRoute` | Пройдено (авто) |
| TC-02 | FR-01 | Паролі `short1` та `nodigitshere` | Помилка перевірки | `Register_WithWeakPassword_ReturnsValidationError` | Пройдено (авто) |
| TC-03 | FR-01 | Пароль `PASSWORD1` без малої літери | Помилка перевірки | Ручна; автотесту немає | Не виконано |
| TC-04 | FR-01 | Двічі зареєструвати ту саму пошту в різному регістрі | Другу спробу відхилено | `Register_SameEmailTwice_IsRejected_IgnoringCase` | Пройдено (авто) |
| TC-05 | FR-01 | Заповнити форму реєстрації у вебі | Вхід виконано, відкрито список подорожей | Ручна; тестів сторінки немає | Не виконано |
| TC-06 | FR-02 | Увійти з правильними поштою та паролем | Токени видано; веб відкриває подорожі | `Login_WithCorrectPassword_Succeeds_IgnoringEmailCase`, `Login_Success_SignsInWithTheAccessTokenAndOpensTrips` | Пройдено (авто) |
| TC-07 | FR-02 | Неправильний пароль; невідома пошта | Однакова відмова; веб показує повідомлення | `Login_WithWrongPassword_ReturnsUnauthorized`, `Login_WithUnknownEmail_GivesTheSameErrorAsAWrongPassword`, `Login_ApiError_ShowsItsMessageAndDoesNotSignIn` | Пройдено (авто) |
| TC-08 | FR-02 | П'ять неправильних паролів поспіль | Обліковий запис тимчасово заблоковано | `Login_LocksTheAccount_AfterFiveWrongPasswords` | Пройдено (авто) |
| TC-09 | FR-02 | Вийти: сервер і сеанс вебу | Refresh-токен відкликано; веб видаляє локальний токен | `Logout_RevokesTheRefreshToken`, `SignOut_RemovesTheTokenNotifiesAndStopsTheTimer` | Пройдено (авто) |
| TC-10 | FR-02 | На різних сторінках вебу натиснути Log out | Користувач виходить із будь-якого екрана | Ручна; тестів макета немає | Не виконано |

### Подорожі та карта

| ID | Вимога | Кроки та дані | Очікуваний результат | Перевірка | Результат |
| --- | --- | --- | --- | --- | --- |
| TC-11 | FR-06 | Створити подорож із коректними даними | Приватна подорож належить користувачу й є в списку | `Create_AsSignedInUser_ReturnsPrivateTripOwnedByUser_AndListsItImmediately` | Пройдено (авто) |
| TC-12 | FR-06 | Порожня назва; дата кінця раніше початку | Помилка; подорож не створено | `Create_WithEmptyTitle_IsRejectedAndNothingIsStored`, `Create_WithEndBeforeStart_IsRejected` | Пройдено (авто) |
| TC-13 | FR-07 | Власник і стороння особа змінюють подорож | Власнику дозволено; чужу приватну не видно, чужу публічну змінити не можна | `Update_ByOwner_ChangesFields`, `Update_ByNonOwnerOfPublicTrip_IsForbiddenAndTripUnchanged`, `Update_ByNonOwnerOfPrivateTrip_IsNotFoundSoExistenceIsNotLeaked` | Пройдено (авто) |
| TC-14 | FR-07 | Видалити подорож; повторити, коли хук повертає помилку | Хуки виконано до видалення; після помилки подорож лишається | `Delete_ByOwner_RemovesTrip_AfterRunningDeletionHooks`, `Delete_WhenAHookFails_KeepsTheTrip` | Пройдено (авто) |
| TC-15 | FR-07 | Видалити через API подорож із маршрутом, позначками й фото | Видалено подорож, точки, позначки, записи та файли фото | Ручна; хуки Api перевірено лише з підробками (`TripDeletionHookTests`, `PhotoMarkerDeletionHookTests`) | Не виконано |
| TC-16 | FR-07 | Видалити подорож у клієнті | Клієнт просить підтвердження | — | Неможливо |
| TC-17 | FR-08 | Список власних подорожей, сортування, пошук у різному регістрі | Лише власні, правильний порядок і збіги | `List_ReturnsOnlyOwnTrips_NewestFirstByDefault`, `List_CanSortOldestFirst`, `List_SearchIgnoresCase`, `TitleSearch_TranslatesToCaseInsensitiveSql` | Пройдено (авто) |
| TC-18 | FR-08 | Список у вебі: дані, порожній, помилка, більше однієї сторінки | Показано подорожі, порожній стан або помилку з повтором; кількість показаних | `TripsPageTests` | Пройдено (авто) |
| TC-19 | FR-08 | Пошук і сортування в клієнті | Користувач шукає за назвою та сортує за датою | — | Неможливо |
| TC-20 | FR-09 | Масштабувати й переміщувати карту жестами в застосунку | Карта реагує на жести | Ручна на пристрої або емуляторі | Не виконано |
| TC-21 | FR-09 | Перемкнути звичайний і супутниковий шари; відкрити карту у вебі | Шар змінюється; веб має карту з керуванням мишею | — | Неможливо |

### Безпека та покриття

| ID | Вимога | Кроки та дані | Очікуваний результат | Перевірка | Результат |
| --- | --- | --- | --- | --- | --- |
| TC-22 | NFR-09 | Preflight із дозволеного та іншого джерела; шаблон `*` у налаштуваннях | Дозволено лише налаштоване джерело; шаблон відхиляє запуск | `Preflight_AllowedOrigin_AllowsTheMethodAndTheClientsHeaders`, `Preflight_OtherOrigin_IsNotAllowed`, `Configuration_Wildcard_IsRejected` | Пройдено (авто) |
| TC-23 | NFR-09 | Перевірити протокол TLS на розгорнутій системі | Лише HTTPS із TLS 1.2+ | Ручна; потрібне розгортання | Не виконано |
| TC-24 | NFR-10 | Зареєструватися й перевірити збережені дані | Пароль не зберігається відкритим текстом | `Register_DoesNotStoreThePassword` | Пройдено (авто) |
| TC-25 | NFR-11 | Перевірити термін дії токена й токен з іншим ключем | Токен діє налаштований час; чужий підпис відхилено | `AccessToken_ExpiresAfterTheConfiguredLifetime`, `AccessToken_SignedWithAnotherKey_IsRejected` | Пройдено (авто) |
| TC-26 | NFR-19 | Виміряти покриття серверного коду командами з розділу [Поріг покриття](#поріг-покриття) | Не менше 70% | Крок `Check line coverage` у CI; локально той самий скрипт | Пройдено: 78,7% рядків 01.12.2026; 88,6% 06.12.2026 (без міграцій) |

## Прогалини та ризики

| Прогалина | Ризик |
| --- | --- |
| Контролери й хуки Api перевірено лише з підробками модулів | Помилка на стику зі справжнім сервісом, базою чи сховищем залишиться непоміченою |
| `Program.cs` без тестів | Пропущена реєстрація хука, неправильний порядок конвеєра чи відкритий ендпоінт поза контролерами не зламає тести |
| Немає тестів із PostgreSQL та MinIO | Обмеження бази, конкурентні записи та робота сховища не перевірені |
| Без тестів сторінка реєстрації, макет і зберігання токена вебу | Регресії входу видно лише вручну |
| Без тестів карта та геолокація мобільного застосунку | Потрібні ручні перевірки на пристрої |
| Без перевірки в браузері карта веб-клієнта: `tripMap.js`, завантаження Leaflet, ширина 360–1920 px | Карта може не показатися або зламати макет, а тести цього не помітять |
| Без перевірки в браузері сторінка гостя: доступ без входу та заголовок `Referer` | Тести бачать лише маршрутизацію в bUnit і мета-тег, а не поведінку браузера |
| Немає наскрізних, навантажувальних тестів і перевірок доступності | NFR щодо продуктивності, надійності та зручності не підтверджені |
