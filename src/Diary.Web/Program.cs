using Diary.Core.Accounts;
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
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<DemoMailSender>();
builder.Services.AddSingleton<IMailSender>(sp => sp.GetRequiredService<DemoMailSender>());
builder.Services.AddScoped<AuthService>(sp => new AuthService(
    sp.GetRequiredService<AccountStore>(),
    sp.GetRequiredService<CredentialsValidator>(),
    sp.GetRequiredService<PasswordHasher>(),
    sp.GetRequiredService<IMailSender>()));
builder.Services.AddScoped<AuthSession>();
builder.Services.AddScoped<AuthFlowState>();

// Стан поточної сесії: користувач, тема, сповіщення.
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ThemeState>();
builder.Services.AddScoped<InAppNotifier>();
builder.Services.AddScoped<INotifier>(sp => sp.GetRequiredService<InAppNotifier>());
builder.Services.AddScoped<StorageService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
