using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Diary.Web.Services;

/// <summary>Світла / темна тема інтерфейсу (як у прототипі Figma); вибір зберігається в браузері.</summary>
public sealed class ThemeState
{
    private const string Key = "diary.theme";
    private readonly ProtectedLocalStorage _storage;

    public ThemeState(ProtectedLocalStorage storage) => _storage = storage;

    public bool IsDark { get; private set; }

    public string Name => IsDark ? "dark" : "light";

    public event Action? Changed;

    public async Task RestoreAsync()
    {
        try
        {
            var stored = await _storage.GetAsync<bool>(Key);
            IsDark = stored.Success && stored.Value;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            IsDark = false;
        }
        Changed?.Invoke();
    }

    public async Task ToggleAsync()
    {
        IsDark = !IsDark;
        Changed?.Invoke();
        await _storage.SetAsync(Key, IsDark);
    }
}
