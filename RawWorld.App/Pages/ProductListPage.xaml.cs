namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class ProductListPage : ContentPage
{
    private readonly ProductListViewModel _vm;

    public ProductListPage(ProductListViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.LoadCommand.Execute(null);
    }
}
