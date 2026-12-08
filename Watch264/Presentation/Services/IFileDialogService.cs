namespace Watch264.Presentation.Services;

public interface IFileDialogService
{
    string? ShowOpenH264Dialog();
    string? ShowSavePngDialog(string defaultFileName);
    string? ShowSaveMp4Dialog(string defaultFileName);
    void ShowError(string title, string message);
}
