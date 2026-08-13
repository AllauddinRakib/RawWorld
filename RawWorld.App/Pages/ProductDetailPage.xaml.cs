namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class ProductDetailPage : ContentPage
{
    private readonly ProductDetailViewModel _vm;

    public ProductDetailPage(ProductDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.LoadCommand.Execute(null);
    }

    /// <summary>Tapping the review count jumps down to the reviews rather than making the user hunt for them.</summary>
    private async void OnReviewCountTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            await PageScroll.ScrollToAsync(ReviewsSection, ScrollToPosition.Start, animated: true);
        }
        catch (Exception)
        {
            // The target is not laid out yet (tapped before the reviews rendered).
            // Scrolling is a convenience; failing to scroll must not crash the page.
        }
    }
}
