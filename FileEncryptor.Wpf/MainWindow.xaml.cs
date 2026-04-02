using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FileEncryptor.Wpf.Services;
using Microsoft.Win32;

namespace FileEncryptor.Wpf;

public partial class MainWindow : Window
{
    private readonly LocalAuthService _auth = new();
    private readonly AppSettingsService _settings = new();
    private readonly ActivityLogService _activityLog = new();
    private readonly DispatcherTimer _heroCarouselTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private int _heroSlideIndex;
    private bool _heroCarouselSkipFadeOnce = true;

    private static readonly string[] HeroHeadlines =
    {
        "Private files, local encryption",
        "Strong keys, your passphrase",
        "Decrypt with confidence",
    };

    private static readonly string[] HeroTaglines =
    {
        "Cipher Nest encrypts on your machine — no cloud upload; your vault stays on this device.",
        "PBKDF2 stretches your passphrase; AES-GCM and ChaCha20-Poly1305 protect what matters.",
        "Every .enc file carries its format — decrypt always picks the right routine from the header.",
    };

    private static readonly string[] HeroImageUris =
    {
        "pack://application:,,,/Assets/hero-auth.png",
        "pack://application:,,,/Assets/Gemini_Generated_Image_rjv1esrjv1esrjv1.png",
        "pack://application:,,,/Assets/Gemini_Generated_Image_wio1yqwio1yqwio1.png",
    };

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ConfigureResponsiveLayout();
        ConfigureResponsiveLayout();
        _heroCarouselTimer.Tick += (_, _) =>
        {
            _heroSlideIndex = (_heroSlideIndex + 1) % HeroHeadlines.Length;
            ApplyHeroCarouselSlide();
        };
        // SelectionChanged can fire mid-init before EncryptButton / EncryptionTypeHint exist; Loaded runs after all fields are set.
        Loaded += (_, _) =>
        {
            RefreshEncryptionTypeUi();
            ApplyHeroCarouselSlide();
            _heroCarouselTimer.Start();
            FilePasswordBox.PasswordContentChanged += (_, _) => UpdateVaultKeyStrength();
            UpdateVaultKeyStrength();
            SelectedFilePath.TextChanged += SelectedFilePath_TextChanged;
            UpdateVaultFileEmptyHint();
        };
    }

    private void SelectedFilePath_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdateVaultFileEmptyHint();

    private void ApplyLastFolderToDialog(FileDialog dlg)
    {
        var d = _settings.LoadLastDirectory();
        if (!string.IsNullOrEmpty(d))
            dlg.InitialDirectory = d;
    }

    private static void RememberFolderFromFile(AppSettingsService settings, string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
            return;
        try
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                settings.SaveLastDirectory(dir);
        }
        catch
        {
            // ignore
        }
    }

    private static string LogFileNameOnly(string path) => Path.GetFileName(path) ?? path;

    private static string TruncateHint(string s, int max)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= max)
            return s;
        return s[..(max - 1)] + "…";
    }

    private void RefreshActivityLog()
    {
        if (ActivityLogView is null)
            return;
        var lines = _activityLog.GetRecentDisplayLines(80);
        ActivityLogView.Text = lines.Count == 0
            ? "No activity yet. Encrypt or decrypt a file to see entries here."
            : string.Join(Environment.NewLine, lines);
    }

    private void UpdateVaultFileEmptyHint()
    {
        if (VaultFileEmptyHint is null)
            return;
        var empty = string.IsNullOrWhiteSpace(SelectedFilePath.Text);
        VaultFileEmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateVaultKeyStrength()
    {
        if (VaultStrengthLabel is null || VaultStrengthBar0 is null || VaultStrengthBar1 is null ||
            VaultStrengthBar2 is null || VaultStrengthBar3 is null)
            return;

        var level = PasswordStrengthMeter.GetLevel(FilePasswordBox.Password);
        var (_, dimColor) = PasswordStrengthMeter.GetLabelAndBarColor(0);
        var dim = new SolidColorBrush(dimColor);
        var (label, barColor) = PasswordStrengthMeter.GetLabelAndBarColor(level);
        VaultStrengthLabel.Text = level == 0 ? "" : "Key · " + label;

        var fill = level == 0 ? dim : new SolidColorBrush(barColor);
        var bars = new[] { VaultStrengthBar0, VaultStrengthBar1, VaultStrengthBar2, VaultStrengthBar3 };
        for (var i = 0; i < bars.Length; i++)
        {
            if (level == 0)
                bars[i].Background = dim;
            else if (i < level)
                bars[i].Background = fill;
            else
                bars[i].Background = dim;
        }
    }

    private void ExportActivityLog_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export activity log",
            Filter = "JSON Lines (*.jsonl)|*.jsonl|All files|*.*",
            FileName = "cipher-nest-activity.jsonl",
        };
        ApplyLastFolderToDialog(dlg);
        if (dlg.ShowDialog(this) != true)
            return;
        try
        {
            _activityLog.ExportTo(dlg.FileName);
            RememberFolderFromFile(_settings, dlg.FileName);
            MessageBox.Show(this, "Activity log exported.", "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearActivityLog_Click(object sender, RoutedEventArgs e)
    {
        var r = MessageBox.Show(
            this,
            "Clear the local activity log on this device? This cannot be undone.",
            "Cipher Nest",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (r != MessageBoxResult.Yes)
            return;
        _activityLog.Clear();
        RefreshActivityLog();
    }

    private void ApplyHeroCarouselSlide()
    {
        if (_heroCarouselSkipFadeOnce)
        {
            ApplyHeroCarouselSlideCore();
            _heroCarouselSkipFadeOnce = false;
            return;
        }

        BeginHeroTransition(ApplyHeroCarouselSlideCore);
    }

    private void ApplyHeroCarouselSlideCore()
    {
        if (HeroAuthHeadline is null || HeroAuthTagline is null || HeroMainHeadline is null || HeroMainTagline is null)
            return;

        var i = _heroSlideIndex;
        var headline = HeroHeadlines[i];
        var tagline = HeroTaglines[i];

        HeroAuthHeadline.Text = headline;
        HeroAuthTagline.Text = tagline;
        HeroMainHeadline.Text = headline;
        HeroMainTagline.Text = tagline;

        if (HeroAuthImage is not null)
            HeroAuthImage.Source = new BitmapImage(new Uri(HeroImageUris[i], UriKind.Absolute));
        if (HeroMainImage is not null)
            HeroMainImage.Source = new BitmapImage(new Uri(HeroImageUris[i], UriKind.Absolute));

        SetHeroDots(HeroAuthDot0, HeroAuthDot1, HeroAuthDot2, i);
        SetHeroDots(HeroMainDot0, HeroMainDot1, HeroMainDot2, i);
    }

    private void BeginHeroTransition(Action applyCore)
    {
        var elements = new UIElement?[]
        {
            HeroAuthSlideContent,
            HeroMainSlideContent,
            HeroAuthImage,
            HeroMainImage,
        }.Where(e => e is not null).Cast<UIElement>().ToArray();

        if (elements.Length == 0)
        {
            applyCore();
            return;
        }

        var fadeOut = new Storyboard();
        foreach (var el in elements)
        {
            var anim = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140));
            Storyboard.SetTarget(anim, el);
            Storyboard.SetTargetProperty(anim, new PropertyPath(UIElement.OpacityProperty));
            fadeOut.Children.Add(anim);
        }

        fadeOut.Completed += (_, _) =>
        {
            applyCore();
            var fadeIn = new Storyboard();
            foreach (var el in elements)
            {
                var animIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
                Storyboard.SetTarget(animIn, el);
                Storyboard.SetTargetProperty(animIn, new PropertyPath(UIElement.OpacityProperty));
                fadeIn.Children.Add(animIn);
            }

            fadeIn.Begin();
        };

        fadeOut.Begin();
    }

    private static void SetHeroDots(Border? d0, Border? d1, Border? d2, int active)
    {
        if (d0 is null || d1 is null || d2 is null)
            return;
        d0.Opacity = active == 0 ? 1 : 0.25;
        d1.Opacity = active == 1 ? 1 : 0.25;
        d2.Opacity = active == 2 ? 1 : 0.25;
    }

    private void HeroCarouselDot_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string s)
            return;
        if (!int.TryParse(s, out var idx) || idx < 0 || idx >= HeroHeadlines.Length)
            return;

        _heroSlideIndex = idx;
        ApplyHeroCarouselSlide();
        _heroCarouselTimer.Stop();
        _heroCarouselTimer.Start();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }
        DragMove();
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMaximizeWindow_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    private const double ResponsiveBreakpointWidth = 900;

    private void ConfigureResponsiveLayout()
    {
        // Switch between split and stacked layout based on available window width.
        var narrow = ActualWidth < ResponsiveBreakpointWidth;

        // Auth (sign in / register)
        if (AuthPanel is not null && AuthScroll is not null && AuthPanel.ColumnDefinitions.Count >= 2 && AuthPanel.RowDefinitions.Count >= 2)
        {
            if (narrow)
            {
                AuthPanel.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                AuthPanel.ColumnDefinitions[1].Width = new GridLength(0);
                AuthPanel.RowDefinitions[0].Height = GridLength.Auto;
                AuthPanel.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);

                AuthScroll.SetValue(Grid.RowProperty, 1);
                AuthScroll.SetValue(Grid.ColumnProperty, 0);
                AuthScroll.Padding = new Thickness(24, 20, 24, 20);
            }
            else
            {
                AuthPanel.ColumnDefinitions[0].Width = new GridLength(0.5, GridUnitType.Star);
                AuthPanel.ColumnDefinitions[1].Width = new GridLength(0.5, GridUnitType.Star);
                AuthPanel.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
                AuthPanel.RowDefinitions[1].Height = new GridLength(0);

                AuthScroll.SetValue(Grid.RowProperty, 0);
                AuthScroll.SetValue(Grid.ColumnProperty, 1);
                AuthScroll.Padding = new Thickness(40, 36, 48, 36);
            }
        }

        // Vault (post sign-in)
        if (MainPanel is not null && MainScroll is not null && MainPanel.ColumnDefinitions.Count >= 2 && MainPanel.RowDefinitions.Count >= 2)
        {
            if (narrow)
            {
                MainPanel.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                MainPanel.ColumnDefinitions[1].Width = new GridLength(0);
                MainPanel.RowDefinitions[0].Height = GridLength.Auto;
                MainPanel.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);

                MainScroll.SetValue(Grid.RowProperty, 1);
                MainScroll.SetValue(Grid.ColumnProperty, 0);
                MainScroll.Padding = new Thickness(24, 20, 24, 20);
            }
            else
            {
                MainPanel.ColumnDefinitions[0].Width = new GridLength(0.5, GridUnitType.Star);
                MainPanel.ColumnDefinitions[1].Width = new GridLength(0.5, GridUnitType.Star);
                MainPanel.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
                MainPanel.RowDefinitions[1].Height = new GridLength(0);

                MainScroll.SetValue(Grid.RowProperty, 0);
                MainScroll.SetValue(Grid.ColumnProperty, 1);
                MainScroll.Padding = new Thickness(40, 36, 48, 36);
            }
        }
    }

    private void ShowAuth()
    {
        LoginPanel.Visibility = Visibility.Visible;
        AuthPanel.Visibility = Visibility.Visible;
        MainPanel.Visibility = Visibility.Collapsed;
    }

    private void ShowMain()
    {
        AuthPanel.Visibility = Visibility.Collapsed;
        MainPanel.Visibility = Visibility.Visible;
        RefreshActivityLog();
    }

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        var email = LoginEmail.Text;
        var password = LoginPassword.Password;
        try
        {
            AuthUser user;
            try
            {
                user = _auth.Login(email, password);
            }
            catch (InvalidOperationException)
            {
                if (!await WebAuthSync.TryEnsureLocalAccountAsync(_auth, email, password))
                {
                    MessageBox.Show(
                        this,
                        "Invalid email or password, or the website is unreachable. Register on the website first, then try again.",
                        "Cipher Nest",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                user = _auth.Login(email, password);
            }

            await CloudActivitySync.TryStoreTokenAsync(email, password);
            LoginPassword.Password = "";
            SetUserLabel(user);
            ShowMain();
            StatusText.Text = "";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenWebsiteLogin_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            WebsiteLinks.OpenInBrowser(WebsiteLinks.Login);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open browser: {ex.Message}", "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenWebsiteRegister_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            WebsiteLinks.OpenInBrowser(WebsiteLinks.Register);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open browser: {ex.Message}", "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Terms_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            this,
            "This is a local desktop app. No cloud terms of service apply to encryption — your data stays on this device.",
            "Terms & Conditions",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void SetUserLabel(AuthUser user)
    {
        var name = $"{user.FirstName ?? ""} {user.LastName ?? ""}".Trim();
        if (!string.IsNullOrEmpty(name))
            UserLabel.Text = $"Hi, {name}";
        else
            UserLabel.Text = $"Signed in as {user.Email}";
    }

    private void SignOut_Click(object sender, RoutedEventArgs e)
    {
        CloudActivitySync.ClearSession();
        FilePasswordBox.Clear();
        SelectedFilePath.Text = "";
        UpdateVaultFileEmptyHint();
        UpdateVaultKeyStrength();
        ShowAuth();
    }

    private void SelectFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choose a file",
            Filter = "All files|*.*"
        };
        ApplyLastFolderToDialog(dlg);
        if (dlg.ShowDialog(this) != true)
            return;
        SelectedFilePath.Text = dlg.FileName;
        RememberFolderFromFile(_settings, dlg.FileName);
        UpdateVaultFileEmptyHint();
    }

    /// <summary>Path from Upload, if it exists on disk.</summary>
    private string? GetUploadedPathIfValid()
    {
        var p = SelectedFilePath.Text?.Trim();
        if (string.IsNullOrEmpty(p) || !File.Exists(p))
            return null;
        return p;
    }

    private string? GetSelectedEncryptionTag()
    {
        if (EncryptionTypeCombo.SelectedItem is ComboBoxItem item)
            return item.Tag as string;
        return null;
    }

    private void RefreshEncryptionTypeUi()
    {
        // Can be called from SelectionChanged during InitializeComponent before named controls are assigned.
        if (EncryptButton is null || EncryptionTypeHint is null || EncryptionTypeCombo is null)
            return;

        EncryptButton.IsEnabled = true;
        EncryptionTypeHint.Visibility = Visibility.Collapsed;
        EncryptButton.ToolTip = "Decrypt always detects the format from the file header.";
    }

    private void EncryptionTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Ignore container churn during init; only refresh when the combo is ready.
        if (!IsLoaded)
            return;
        RefreshEncryptionTypeUi();
    }

    private async void Encrypt_Click(object sender, RoutedEventArgs e)
    {
        var formatTag = GetSelectedEncryptionTag() ?? CryptoService.FormatEncapp1;

        var key = FilePasswordBox.Password;
        if (string.IsNullOrEmpty(key))
        {
            MessageBox.Show(this, "Enter your key first.", "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var inputPath = GetUploadedPathIfValid();
        if (inputPath is null)
        {
            var open = new OpenFileDialog { Title = "Choose file to encrypt", Filter = "All files|*.*" };
            ApplyLastFolderToDialog(open);
            if (open.ShowDialog(this) != true)
                return;
            inputPath = open.FileName;
            SelectedFilePath.Text = inputPath;
            RememberFolderFromFile(_settings, inputPath);
        }

        var suggested = Path.GetFileName(inputPath) + ".enc";
        var save = new SaveFileDialog
        {
            Title = "Save encrypted file",
            Filter = "Encrypted (*.enc)|*.enc|All files|*.*",
            FileName = suggested
        };
        ApplyLastFolderToDialog(save);
        if (save.ShowDialog(this) != true)
            return;
        RememberFolderFromFile(_settings, save.FileName);

        StatusText.Text = "Encrypting…";
        try
        {
            var outPath = await System.Threading.Tasks.Task.Run(() =>
                CryptoService.EncryptFile(inputPath, key, save.FileName, formatTag));
            StatusText.Text = $"Encrypted file saved:\n{outPath}";
            await AppendActivityAndSyncAsync(new ActivityEntry
            {
                Utc = DateTime.UtcNow,
                Kind = "Encrypt",
                Success = true,
                InputFile = LogFileNameOnly(inputPath),
                OutputFile = LogFileNameOnly(outPath),
            });
        }
        catch (Exception ex)
        {
            StatusText.Text = "";
            var msg = CryptoUiMessages.Format(ex);
            MessageBox.Show(this, msg, "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Error);
            await AppendActivityAndSyncAsync(new ActivityEntry
            {
                Utc = DateTime.UtcNow,
                Kind = "Encrypt",
                Success = false,
                InputFile = LogFileNameOnly(inputPath),
                ErrorHint = TruncateHint(msg, 200),
            });
        }
    }

    private async void Decrypt_Click(object sender, RoutedEventArgs e)
    {
        var key = FilePasswordBox.Password;
        if (string.IsNullOrEmpty(key))
        {
            MessageBox.Show(this, "Enter your key first.", "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var inputPath = GetUploadedPathIfValid();
        if (inputPath is null || !inputPath.EndsWith(".enc", StringComparison.OrdinalIgnoreCase))
        {
            var open = new OpenFileDialog
            {
                Title = "Choose encrypted file",
                Filter = "Encrypted (*.enc)|*.enc|All files|*.*"
            };
            ApplyLastFolderToDialog(open);
            if (open.ShowDialog(this) != true)
                return;
            inputPath = open.FileName;
            SelectedFilePath.Text = inputPath;
            RememberFolderFromFile(_settings, inputPath);
        }

        string suffix;
        try
        {
            suffix = CryptoService.ReadOriginalSuffixFromEncryptedFile(inputPath);
        }
        catch (Exception ex)
        {
            var msg = CryptoUiMessages.Format(ex);
            MessageBox.Show(this, msg, "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Error);
            await AppendActivityAndSyncAsync(new ActivityEntry
            {
                Utc = DateTime.UtcNow,
                Kind = "Decrypt",
                Success = false,
                InputFile = LogFileNameOnly(inputPath),
                ErrorHint = TruncateHint(msg, 200),
            });
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(inputPath);
        var save = new SaveFileDialog
        {
            Title = "Save decrypted file",
            Filter = "All files|*.*",
            FileName = stem + suffix
        };
        ApplyLastFolderToDialog(save);
        if (save.ShowDialog(this) != true)
            return;
        RememberFolderFromFile(_settings, save.FileName);

        StatusText.Text = "Decrypting…";
        try
        {
            var outPath = await System.Threading.Tasks.Task.Run(() =>
                CryptoService.DecryptFile(inputPath, key, save.FileName));
            StatusText.Text = $"Decrypted file saved:\n{outPath}";
            await AppendActivityAndSyncAsync(new ActivityEntry
            {
                Utc = DateTime.UtcNow,
                Kind = "Decrypt",
                Success = true,
                InputFile = LogFileNameOnly(inputPath),
                OutputFile = LogFileNameOnly(outPath),
            });
        }
        catch (Exception ex)
        {
            StatusText.Text = "";
            var msg = CryptoUiMessages.Format(ex);
            MessageBox.Show(this, msg, "Cipher Nest", MessageBoxButton.OK, MessageBoxImage.Error);
            await AppendActivityAndSyncAsync(new ActivityEntry
            {
                Utc = DateTime.UtcNow,
                Kind = "Decrypt",
                Success = false,
                InputFile = LogFileNameOnly(inputPath),
                ErrorHint = TruncateHint(msg, 200),
            });
        }
    }

    private async Task AppendActivityAndSyncAsync(ActivityEntry entry)
    {
        _activityLog.Append(entry);
        RefreshActivityLog();
        await CloudActivitySync.TryPostActivityAsync(entry);
    }

    private void VaultScroll_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = DragDropEffects.Copy;
        else
            e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void VaultScroll_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;
        var path = paths[0];
        if (File.Exists(path))
        {
            SelectedFilePath.Text = path;
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    _settings.SaveLastDirectory(dir);
            }
            catch
            {
                // ignore
            }

            UpdateVaultFileEmptyHint();
        }
    }
}
