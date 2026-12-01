using System.Windows;

namespace SvnManager.App.Views;

public partial class TextPromptDialog : Window
{
    public TextPromptDialog(string title, string label, string initialValue)
    {
        InitializeComponent();
        Title = title;
        LabelText.Text = label;
        ValueBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            ValueBox.Focus();
            ValueBox.SelectAll();
        };
    }

    public string? Result { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Result = ValueBox.Text.Trim();
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
