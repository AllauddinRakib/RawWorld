namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class WishlistPage : ContentPage
{
    private readonly WishlistViewModel _vm;

    public WishlistPage(WishlistViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing() => _vm.LoadCommand.Execute(null);
}
