namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class DealsPage : ContentPage
{
    private readonly DealsViewModel _vm;

    public DealsPage(DealsViewModel vm)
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
