using Diary.Core.Accounts;
using Diary.Core.Media;
using Diary.Core.Notes;
using Diary.Core.Storage;
using Diary.Web.Components;
using Diary.Web.Services;
using Microsoft.Data.Sqlite;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Сховище «Нотатки та категорії»: файл SQLite у App_Data.
var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(dataDir, "diary.db")
}.ToString();

// Одне з'єднання на сесію користувача (Blazor circuit), бо SqliteConnection не потокобезпечне.
builder.Services.AddScoped(_ => new SqliteConnection(connectionString));
builder.Services.AddScoped(sp => new NoteRepository(sp.GetRequiredService<SqliteConnection>()));

// Бізнес-логіка з Diary.Core.
builder.Services.AddSingleton<NoteValidator>();
builder.Services.AddSingleton<CredentialsValidator>();

// Автентифікація: сховище облікових записів, хешування, демо-пошта, сесії.
builder.Services.AddScoped(sp => new AccountStore(sp.GetRequiredService<SqliteConnection>()));
builder.Services.AddScoped<NoteSharing>();
builder.Services.AddScoped<UserNames>();
builder.Services.AddScoped<AccountDeletion>();
builder.Services.AddScoped<ModerationService>();

// Адміністратор (модерує публічні нотатки): логін і пароль — в appsettings.json, секція Admin.
var adminSection = builder.Configuration.GetSection("Admin");
var adminAccount = new AdminAccount(adminSection["Login"] ?? "admin");
builder.Services.AddSingleton(adminAccount);
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<IMailSender, DemoMailSender>();
// Справжньої пошти в демо немає, тож код підтвердження фіксований (Auth:DemoCode в appsettings.json).
// Без цього налаштування AuthService генерує випадковий код.
var demoCode = builder.Configuration["Auth:DemoCode"];
builder.Services.AddScoped<AuthService>(sp => new AuthService(
    sp.GetRequiredService<AccountStore>(),
    sp.GetRequiredService<CredentialsValidator>(),
    sp.GetRequiredService<PasswordHasher>(),
    sp.GetRequiredService<IMailSender>(),
    newCode: demoCode is null ? null : () => demoCode));
builder.Services.AddScoped<AuthSession>();
builder.Services.AddScoped<AuthFlowState>();

// Стан поточної сесії: користувач, тема, сповіщення.
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ThemeState>();
builder.Services.AddScoped<InAppNotifier>();
builder.Services.AddScoped<INotifier>(sp => sp.GetRequiredService<InAppNotifier>());

// Медіа нотаток і ліміт сховища. Для демо ліміт без Premium можна зменшити в appsettings (Storage:FreeLimitMb).
var freeLimitMb = builder.Configuration.GetValue<long?>("Storage:FreeLimitMb");
builder.Services.AddScoped(sp => new StorageService(
    sp.GetRequiredService<INotifier>(),
    isPremium => isPremium || freeLimitMb is null ? StoragePlan.LimitFor(isPremium) : freeLimitMb.Value * 1024 * 1024));
builder.Services.AddSingleton(new LocalFileStorage(Path.Combine(dataDir, "media")));
builder.Services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<LocalFileStorage>());
builder.Services.AddSingleton<MediaValidator>();
builder.Services.AddScoped(sp => new MediaRepository(sp.GetRequiredService<SqliteConnection>()));
builder.Services.AddScoped<MediaService>();

var app = builder.Build();

if (adminSection["Password"] is { } adminPassword)
{
    using var scope = app.Services.CreateScope();
    adminAccount.EnsureCreated(
        scope.ServiceProvider.GetRequiredService<AccountStore>(),
        scope.ServiceProvider.GetRequiredService<PasswordHasher>(),
        adminSection["Email"] ?? "admin@diary.local",
        adminPassword);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

// Віддача медіафайлів; імена випадкові (guid), тож їх неможливо вгадати.
app.MapGet("/media/{name}", (string name, LocalFileStorage files) =>
    files.Find(name) is { } path
        ? Results.File(path, MediaValidator.ContentTypeFor(name), enableRangeProcessing: true)
        : Results.NotFound());

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
