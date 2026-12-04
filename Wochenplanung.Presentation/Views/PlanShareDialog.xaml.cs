using System.Windows;
using System.Windows.Media.Imaging;
using Wochenplanung.Presentation.Localization;

namespace Wochenplanung.Presentation.Views;

public partial class PlanShareDialog : Window
{
    public bool StopRequested { get; private set; }

    public PlanShareDialog(string url, BitmapImage? qr, IReadOnlyList<string>? extraUrls = null)
    {
        InitializeComponent();
        HintText.Text = UiText.PlanShareHint;
        UrlBox.Text = url;
        if (qr != null)
            QrImage.Source = qr;
        if (extraUrls is { Count: > 0 })
        {
            ExtraHint.Visibility = Visibility.Visible;
            ExtraUrlBox.Visibility = Visibility.Visible;
            ExtraUrlBox.Text = string.Join(Environment.NewLine, extraUrls);
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        StopRequested = true;
        Close();
    }
}
