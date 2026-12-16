using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Commands;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Desktop.Dialogs;

/// <summary>Справка F1. Строится из тех же списков, по которым работают клавиши и командная строка.</summary>
public sealed partial class HelpDialog : OverlayDialog
{
    public HelpDialog()
    {
        InitializeComponent();
        foreach (var group in ViewerCommands.All.GroupBy(command => command.Group))
        {
            var column = group.Key is CommandGroup.View or CommandGroup.File or CommandGroup.Application
                ? RightColumn
                : LeftColumn;
            column.Children.Add(new TextBlock { Text = ViewerCommands.TitleOf(group.Key), Classes = { "section" } });
            foreach (var command in group)
            {
                column.Children.Add(Row(string.Join(", ", ViewerCommands.DisplayGestures(command)), command.Title, 150));
            }
        }

        foreach (var option in ViewerOptions.All)
        {
            OptionsList.Children.Add(Row(option.Usage, option.Description, 200));
        }

        FormatsText.Text = string.Join(", ", ImageFormats.Extensions);
        CloseButton.Click += (_, _) => Close(accepted: true);
    }

    protected override void FocusMainControl() => Scroll.Focus();

    private static Grid Row(string key, string description, double keyWidth)
    {
        var text = new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(text, 1);
        return new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(keyWidth, GridUnitType.Pixel), new ColumnDefinition(1, GridUnitType.Star)],
            Margin = new Thickness(0, 2),
            Children = { new TextBlock { Text = key, FontWeight = FontWeight.SemiBold }, text },
        };
    }
}
