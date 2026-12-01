# ADR-0005. Окремий проєкт Framework

Запис пояснює, чому серверний код ASP.NET Core відокремлено від SharedKernel. Він призначений для розробників сервера та веб-клієнта.

Станом на 01.12.2026.

## Статус

Прийнято. Зроблено в TT-6 (25.11.2026), перед додаванням веб-клієнта.

## Контекст

SharedKernel спільний для сервера й веб-клієнта на Blazor WebAssembly. Спочатку він містив і серверний код: базовий контролер, поточного користувача, перетворення результатів на HTTP-відповіді та обробку винятків. Інструкція до лабораторної роботи № 4 забороняє SharedKernel залежати від ASP.NET Core.

## Рішення

Код, якому потрібен ASP.NET Core, перенесено в [TripTracker.Framework](../../../src/server/TripTracker.Server/TripTracker.Framework/), щоб веб-клієнт міг посилатися на SharedKernel. SharedKernel не має посилання на ASP.NET Core, а Framework використовує лише Api.

## Наслідки

- [Веб-клієнт](../../../src/web/TripTracker.Web/) використовує ті самі DTO, що й сервер, і з проєктів TripTracker посилається лише на SharedKernel; це перевіряє `ProjectReferenceTests`.
- Простори імен під час перенесення не змінювали, тому код у Framework має простір імен `TripTracker.SharedKernel.TripTracker.Framework`.
- У SharedKernel лишилася папка `TripTracker.Framework` з назвами ролей (`RoleNames`); це не проєкт Framework.
- Нові залежності SharedKernel потрібно перевіряти на сумісність із WebAssembly.

## Розглянуті альтернативи

Не зафіксовано.
