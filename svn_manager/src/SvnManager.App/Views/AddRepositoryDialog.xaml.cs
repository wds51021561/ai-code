using System.IO;
using System.Windows;
using Microsoft.Win32;
using SvnManager.App.Services;

namespace SvnManager.App.Views;

public partial class AddRepositoryDialog : Window
{
    public AddRepositoryDialog()
    {
        InitializeComponent();
    }

    public AddRepositoryRequest? Result { get; private set; }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择 SVN 工作副本根目录",
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == true)
        {
            PathBox.Text = dialog.FolderName;
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                NameBox.Text = new DirectoryInfo(dialog.FolderName).Name;
            }
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var path = PathBox.Text.Trim().Trim('"');
        if (!Directory.Exists(path))
        {
            MessageBox.Show(this, "请选择存在的工作副本目录。", "路径无效", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!Directory.Exists(Path.Combine(path, ".svn")))
        {
            var proceed = MessageBox.Show(
                this,
                "该目录下没有找到 .svn 目录，可能不是工作副本根目录，或使用外部工作副本。是否仍然添加？",
                "确认目录",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (proceed != MessageBoxResult.Yes)
            {
                return;
            }
        }

        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            name = new DirectoryInfo(path).Name;
        }

        var username = string.IsNullOrWhiteSpace(UserBox.Text) ? null : UserBox.Text.Trim();
        Result = new AddRepositoryRequest(name, path, username);
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
