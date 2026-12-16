namespace ImageViewer.Desktop.Dialogs;

/// <summary>Запрашивает новое имя. Если переименовать не удалось, показывает причину и остаётся открытым.</summary>
public sealed partial class RenameDialog : OverlayDialog
{
    public RenameDialog(string fileName, Action<string> rename)
    {
        InitializeComponent();
        var extension = Path.GetExtension(fileName);
        ExtensionText.Text = extension;
        NameBox.Text = Path.GetFileNameWithoutExtension(fileName);
        CancelButton.Click += (_, _) => Close(accepted: false);
        AcceptButton.Click += (_, _) =>
        {
            try
            {
                // Расширение показано рядом с полем, поэтому дописываем его сами. Пустое имя проверит ядро.
                var name = NameBox.Text?.Trim() ?? "";
                rename(name.Length == 0 ? name : name + extension);
                Close(accepted: true);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            {
                ErrorText.Text = exception.Message;
                ErrorText.IsVisible = true;
                NameBox.Focus();
            }
        };
    }

    protected override void FocusMainControl()
    {
        NameBox.Focus();
        NameBox.SelectAll();
    }
}
