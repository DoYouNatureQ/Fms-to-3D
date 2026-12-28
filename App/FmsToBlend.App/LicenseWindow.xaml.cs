using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Navigation;

namespace FmsToBlend.App;

public partial class LicenseWindow : Window
{
    private const string AgreementResourceSuffix = "LICENSE_Fonts.txt";

    private bool _agreementOpen;

    public LicenseWindow()
    {
        InitializeComponent();
        FocusHelper.Attach(this);
        Version version = typeof(LicenseWindow).Assembly.GetName().Version ?? new Version(1, 0);
        Subtitle.Text = $"Fms to 3D V{version.Major}.{version.Minor}";
        RefreshAgreementToggle();
        LoadAgreement();

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape)
            {
                return;
            }
            Close();
            e.Handled = true;
        };
    }

    private void RefreshAgreementToggle()
    {
        AgreementToggle.Inlines.Clear();
        AgreementToggle.Inlines.Add(new System.Windows.Documents.Run(_agreementOpen ? "收起字体许可协议" : "查看字体许可协议"));
    }

    private void AgreementToggle_Click(object sender, RoutedEventArgs e)
    {
        _agreementOpen = !_agreementOpen;
        TextCard.Visibility = _agreementOpen ? Visibility.Visible : Visibility.Collapsed;
        RefreshAgreementToggle();

        if (!_agreementOpen)
        {
            return;
        }
        AgreementText.CaretIndex = 0;
        AgreementText.ScrollToHome();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowBackdrop.ApplyDialog(this, ThemeManager.IsDark);
    }

    private void LoadAgreement()
    {
        try
        {
            var asm = typeof(LicenseWindow).Assembly;
            string? name = Array.Find(asm.GetManifestResourceNames(),
                n => n.EndsWith(AgreementResourceSuffix, StringComparison.OrdinalIgnoreCase));

            if (name is null)
            {
                AgreementText.Text = "License text is missing from this build.";
                return;
            }

            using var stream = asm.GetManifestResourceStream(name);
            if (stream is null)
            {
                AgreementText.Text = "License text is missing from this build.";
                return;
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            AgreementText.Text = Reflow(reader.ReadToEnd());
            AgreementText.CaretIndex = 0;
            AgreementText.ScrollToHome();
        }
        catch (Exception)
        {
            AgreementText.Text = "License text could not be loaded.";
        }
    }

    private static string Reflow(string raw)
    {
        var output = new StringBuilder();
        var paragraph = new StringBuilder();

        void FlushParagraph()
        {
            if (paragraph.Length == 0)
            {
                return;
            }
            output.AppendLine(paragraph.ToString());
            paragraph.Clear();
        }

        foreach (string line in raw.Replace("\r\n", "\n").Split('\n'))
        {
            string text = line.Trim();

            if (text.Length == 0)
            {
                FlushParagraph();
                if (output.Length > 0)
                {
                    output.AppendLine();
                }
                continue;
            }

            if (text.Trim('-').Length == 0)
            {
                FlushParagraph();
                output.AppendLine(text);
                output.AppendLine();
                continue;
            }

            bool startsSection = text[0] == '"' ||
                                 (char.IsDigit(text[0]) && text.Length > 1 && (text[1] == '.' || text[1] == ')'));
            if (startsSection)
            {
                FlushParagraph();
            }

            if (paragraph.Length > 0)
            {
                paragraph.Append(' ');
            }
            paragraph.Append(text);
        }

        FlushParagraph();
        return output.ToString().TrimEnd();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = e.Uri.AbsoluteUri, UseShellExecute = true });
        }
        catch (Exception)
        {
        }

        e.Handled = true;
    }
}
