namespace ImageViewer.Desktop.Dialogs;

/// <summary>Вопрос с подтверждением.</summary>
public sealed partial class ConfirmDialog : OverlayDialog
{
    public ConfirmDialog(string title, string message, string acceptText)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        AcceptButton.Content = acceptText;
        AcceptButton.Click += (_, _) => Close(accepted: true);
        CancelButton.Click += (_, _) => Close(accepted: false);
    }

    protected override void FocusMainControl() => AcceptButton.Focus();
}
