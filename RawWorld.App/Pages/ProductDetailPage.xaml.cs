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

    protected override void OnAppearing() => _vm.LoadCommand.Execute(null);
}
