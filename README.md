# Цифровий щоденник — Diary.Core

Модуль бізнес-логіки «Цифрового щоденника» і автоматизовані тести до нього.
Команда КС_23_team6, лабораторна робота «Автоматизоване тестування ПЗ».

## Що реалізовано

| Компонент | Призначення | Історія Jira |
|---|---|---|
| `NoteValidator` | назва, текст і категорія нотатки, рівень доступу | SCRUM-7, SCRUM-24 |
| `CredentialsValidator` | пароль і його повтор, e-mail, код підтвердження | SCRUM-14, SCRUM-17 |
| `NoteRepository` | збереження, редагування, видалення, список нотаток (SQLite) | SCRUM-7, SCRUM-11, SCRUM-13, SCRUM-19 |
| `StorageLimit`, `StorageService` | ліміт сховища медіа і сповіщення через `INotifier` | SCRUM-39 |

## Підготовка середовища

Потрібен .NET SDK 8.0 (версія задана в `global.json`, підходить будь-яка 8.0.1xx або новіша 8.0.x).

| Дія | Windows (PowerShell) | Linux / macOS (bash, zsh) |
|---|---|---|
| Встановити SDK | `winget install Microsoft.DotNet.SDK.8` | Linux: `sudo apt install dotnet-sdk-8.0`; macOS: інсталятор з https://dotnet.microsoft.com/download/dotnet/8.0 |
| Перевірити версію | `dotnet --version` | `dotnet --version` |
| Клонувати репозиторій | `git clone https://github.com/flovnes/diaryproject.git` | те саме |
| Відновити інструменти (ReportGenerator) | `dotnet tool restore` | `dotnet tool restore` |

Пакети й інструменти мають зафіксовані версії (`Diary.Tests.csproj`, `.config/dotnet-tools.json`), тому на всіх ОС збирається те саме.

## Запуск вебзастосунку

```bash
dotnet run --project src/Diary.Web
```

Застосунок відкривається за адресою з консолі (наприклад, http://localhost:5000). Дані зберігаються у файлі `src/Diary.Web/App_Data/diary.db`, медіафайли нотаток — у `src/Diary.Web/App_Data/media/`.

Публічні нотатки з'являються в стрічці після схвалення адміністратором. Обліковий запис адміністратора створюється під час запуску: логін **admin**, пароль **1234admin** (секція `Admin` в `appsettings.json`); у нього в нижньому меню є вкладка «Review».

Справжньої пошти в демо немає: код підтвердження реєстрації й відновлення пароля завжди **474747** (`Auth:DemoCode` в `appsettings.json`; якщо прибрати це налаштування, код генерується випадково).

У режимі розробки ліміт сховища без Premium зменшено до 5 МБ (`Storage:FreeLimitMb` в `appsettings.Development.json`), щоб попередження про 80 % легко показати на демо. Без цього налаштування діють ліміти зі `StoragePlan`: 100 МБ, з Premium — 1 ГБ.

## Запуск тестів

Одна команда, однакова для Windows, Linux і macOS:

```bash
dotnet test
```

Один клас або один тест:

```bash
dotnet test --filter "FullyQualifiedName~NoteValidatorTests"
dotnet test --filter "FullyQualifiedName~ValidateTitle_EmptyTitle_ThrowsWithFigmaMessage"
```

## Покриття коду

Покриття рядків і гілок збирає coverlet, HTML-звіт будує ReportGenerator. Згенерований компілятором код виключено в `coverlet.runsettings`.

Windows (PowerShell):

```powershell
dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:coverage-report -reporttypes:Html
start coverage-report/index.html
```

Linux / macOS:

```bash
dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:coverage-report -reporttypes:Html
open coverage-report/index.html   # Linux: xdg-open
```

Перед повторним вимірюванням видаліть стару папку `TestResults`, інакше звіт об'єднає кілька запусків.

## Структура

```
src/Diary.Core/     бізнес-логіка (валідація, нотатки, пошук, медіа, ліміт сховища)
src/Diary.Web/      вебзастосунок (Blazor Server)
tests/Diary.Tests/  тести (xUnit)
docs/               середовище, тест-кейси, виведення тестів для етапів TDD
```
