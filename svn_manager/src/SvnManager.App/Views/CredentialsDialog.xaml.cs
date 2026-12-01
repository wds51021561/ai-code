using System.Windows;
using SvnManager.App.Models;

namespace SvnManager.App.Views;

public partial class CredentialsDialog : Window
{
    public CredentialsDialog(string repositoryName, string? defaultUsername)
    {
        InitializeComponent();
        HeaderText.Text = $"仓库“{repositoryName}”需要认证，请填写 SVN 账号。";
        UserBox.Text = defaultUsername ?? string.Empty;
        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(UserBox.Text))
            {
                UserBox.Focus();
            }
            else
            {
                PasswordBox.Focus();
            }
        };
    }

    public SvnCredentials? Result { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var username = UserBox.Text.Trim();
        if (username.Length == 0)
        {
            MessageBox.Show(this, "请输入用户名。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Result = new SvnCredentials(username, PasswordBox.Password);
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
