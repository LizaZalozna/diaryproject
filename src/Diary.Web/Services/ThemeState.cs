namespace Diary.Web.Services;

/// <summary>Світла / темна тема інтерфейсу (як у прототипі Figma).</summary>
public sealed class ThemeState
{
    public bool IsDark { get; private set; }

    public string Name => IsDark ? "dark" : "light";

    public event Action? Changed;

    public void Toggle()
    {
        IsDark = !IsDark;
        Changed?.Invoke();
    }
}
