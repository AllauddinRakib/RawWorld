namespace RawWorld.App.Pages;

using RawWorld.App.ViewModels;

public partial class OrderDetailPage : ContentPage
{
    private readonly OrderDetailViewModel _vm;

    public OrderDetailPage(OrderDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing() => _vm.LoadCommand.Execute(null);
}
