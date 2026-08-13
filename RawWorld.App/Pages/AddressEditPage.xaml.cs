namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class AddressEditPage : ContentPage
{
    private readonly AddressEditViewModel _vm;

    public AddressEditPage(AddressEditViewModel vm)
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
