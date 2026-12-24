namespace FileOrganizerPro.Views;

/// <summary>Pages re-read Loc strings when the language or theme changes.</summary>
public interface ILocalizedPage
{
    void ApplyTexts();
}
