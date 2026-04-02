using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FileEncryptor.Wpf;

public partial class PasswordWithReveal : UserControl
{
    private bool _revealed;

    public PasswordWithReveal()
    {
        InitializeComponent();
    }

    public string Password
    {
        get => _revealed ? Plain.Text : Masked.Password;
        set
        {
            var v = value ?? "";
            Masked.Password = v;
            Plain.Text = v;
            if (string.IsNullOrEmpty(v) && _revealed)
            {
                Plain.Visibility = Visibility.Collapsed;
                Masked.Visibility = Visibility.Visible;
                RevealIcon.Text = "\uE890";
                RevealButton.ToolTip = "Show password";
                _revealed = false;
            }
        }
    }

    public void Clear()
    {
        Password = "";
    }

    public event EventHandler? PasswordContentChanged;

    private void Masked_PasswordChanged(object sender, RoutedEventArgs e) =>
        PasswordContentChanged?.Invoke(this, EventArgs.Empty);

    private void Plain_TextChanged(object sender, TextChangedEventArgs e) =>
        PasswordContentChanged?.Invoke(this, EventArgs.Empty);

    private void RevealButton_Click(object sender, RoutedEventArgs e)
    {
        if (_revealed)
        {
            Masked.Password = Plain.Text;
            Plain.Visibility = Visibility.Collapsed;
            Masked.Visibility = Visibility.Visible;
            RevealIcon.Text = "\uE890";
            RevealButton.ToolTip = "Show password";
            _revealed = false;
            Masked.Focus();
            Keyboard.Focus(Masked);
        }
        else
        {
            Plain.Text = Masked.Password;
            Masked.Visibility = Visibility.Collapsed;
            Plain.Visibility = Visibility.Visible;
            RevealIcon.Text = "\uE8F7";
            RevealButton.ToolTip = "Hide password";
            _revealed = true;
            Plain.Focus();
            Keyboard.Focus(Plain);
        }
    }
}
