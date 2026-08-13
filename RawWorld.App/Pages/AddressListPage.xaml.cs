namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class AddressListPage : ContentPage
{
    private readonly AddressListViewModel _vm;

    public AddressListPage(AddressListViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    // Reloads on every appearance so returning from the editor shows the saved change.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.LoadCommand.Execute(null);
    }
}
