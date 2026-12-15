namespace BlazorApp.Domain.Entities;

/// <summary>Runtime setting stored in the database (key/value), editable without redeploying.</summary>
public class AppSetting
{
    public required string Key { get; set; }
    public string? Value { get; set; }
}
