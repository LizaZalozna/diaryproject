namespace Diary.Web.Components.Shared;

/// <summary>Пункт випадного списку: значення й підпис.</summary>
public sealed record DropdownOption<TValue>(TValue Value, string Label);
