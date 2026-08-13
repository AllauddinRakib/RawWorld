namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class AdminProductViewModel : BaseViewModel
{
    private readonly ApiService _api;

    public ObservableCollection<ProductModel> Products { get; } = [];
    public ObservableCollection<CategoryModel> Categories { get; } = [];

    public string NewName { get; set; } = "";
    public string NewDescription { get; set; } = "";
    public string NewPrice { get; set; } = "";
    public string NewCompareAtPrice { get; set; } = "";
    public string NewStock { get; set; } = "";
    public string NewImageUrls { get; set; } = "";
    public CategoryModel? SelectedCategory { get; set; }

    private int? _editingProductId;
    public bool IsEditing => _editingProductId.HasValue;
    public string SubmitButtonText => IsEditing ? "Update Product" : "Add Product";

    public string NewCategoryName { get; set; } = "";

    public ICommand LoadCommand { get; }
    public ICommand SaveProductCommand { get; }
    public ICommand EditProductCommand { get; }
    public ICommand CancelEditCommand { get; }
    public ICommand DeleteProductCommand { get; }
    public ICommand AddCategoryCommand { get; }
    public ICommand DeleteCategoryCommand { get; }

    public AdminProductViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        SaveProductCommand = new Command(async () => await SaveProduct());
        EditProductCommand = new Command<ProductModel>(BeginEdit);
        CancelEditCommand = new Command(ResetForm);
        DeleteProductCommand = new Command<int>(async id => await DeleteProduct(id));
        AddCategoryCommand = new Command(async () => await AddCategory());
        DeleteCategoryCommand = new Command<int>(async id => await DeleteCategory(id));
    }

    private async Task Load()
    {
        IsBusy = true;
        var cats = await _api.GetCategoriesAsync();
        Categories.Clear();
        foreach (var c in cats ?? []) Categories.Add(c);
        SelectedCategory ??= Categories.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedCategory));

        var result = await _api.GetProductsAsync(pageSize: 200);
        Products.Clear();
        foreach (var p in result?.Items ?? []) Products.Add(p);
        IsBusy = false;
    }

    private void BeginEdit(ProductModel p)
    {
        _editingProductId = p.Id;
        NewName = p.Name;
        NewDescription = p.Description;
        NewPrice = p.Price.ToString("F2");
        NewCompareAtPrice = p.CompareAtPrice?.ToString("F2") ?? "";
        NewStock = p.Stock.ToString();
        NewImageUrls = string.Join(", ", p.ImageUrls);
        SelectedCategory = Categories.FirstOrDefault(c => c.Id == p.CategoryId);
        NotifyFormChanged();
    }

    private void ResetForm()
    {
        _editingProductId = null;
        NewName = ""; NewDescription = ""; NewPrice = ""; NewStock = ""; NewImageUrls = "";
        NewCompareAtPrice = "";
        SelectedCategory = Categories.FirstOrDefault();
        NotifyFormChanged();
    }

    private void NotifyFormChanged()
    {
        OnPropertyChanged(nameof(NewName));
        OnPropertyChanged(nameof(NewDescription));
        OnPropertyChanged(nameof(NewPrice));
        OnPropertyChanged(nameof(NewCompareAtPrice));
        OnPropertyChanged(nameof(NewStock));
        OnPropertyChanged(nameof(NewImageUrls));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(SubmitButtonText));
    }

    private async Task SaveProduct()
    {
        if (string.IsNullOrWhiteSpace(NewName) ||
            string.IsNullOrWhiteSpace(NewDescription) ||
            string.IsNullOrWhiteSpace(NewPrice) ||
            string.IsNullOrWhiteSpace(NewStock))
        {
            await Shell.Current.DisplayAlert("Error", "Please fill in all fields", "OK");
            return;
        }

        if (!decimal.TryParse(NewPrice, out decimal price))
        {
            await Shell.Current.DisplayAlert("Error", "Invalid price", "OK");
            return;
        }

        if (!int.TryParse(NewStock, out int stock))
        {
            await Shell.Current.DisplayAlert("Error", "Invalid stock quantity", "OK");
            return;
        }

        // Blank means "not on offer"; a value must parse and sit above the sale price
        // or the savings badge would be nonsense.
        decimal? compareAtPrice = null;
        if (!string.IsNullOrWhiteSpace(NewCompareAtPrice))
        {
            if (!decimal.TryParse(NewCompareAtPrice, out var wasPrice) || wasPrice <= price)
            {
                await Shell.Current.DisplayAlert("Error",
                    "The 'was' price must be a number greater than the current price.", "OK");
                return;
            }
            compareAtPrice = wasPrice;
        }

        var imageUrls = NewImageUrls.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

        IsBusy = true;
        bool success;
        if (IsEditing)
            success = await _api.UpdateProductAsync(_editingProductId!.Value, NewName, NewDescription,
                price, compareAtPrice, stock, SelectedCategory?.Id, imageUrls);
        else
            success = await _api.CreateProductAsync(NewName, NewDescription, price, compareAtPrice,
                stock, SelectedCategory?.Id, imageUrls) != null;
        IsBusy = false;

        if (success)
        {
            await Shell.Current.DisplayAlert("Success", IsEditing ? "Product updated!" : $"'{NewName}' added successfully!", "OK");
            ResetForm();
            await Load();
        }
        else
        {
            await Shell.Current.DisplayAlert("Error", "Could not save product. Try again.", "OK");
        }
    }

    private async Task DeleteProduct(int productId)
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Delete Product", "Are you sure you want to delete this product?", "Delete", "Cancel");
        if (!confirm) return;

        IsBusy = true;
        var success = await _api.DeleteProductAsync(productId);
        IsBusy = false;

        if (success) await Load();
        else await Shell.Current.DisplayAlert("Error", "Could not delete product", "OK");
    }

    private async Task AddCategory()
    {
        if (string.IsNullOrWhiteSpace(NewCategoryName)) return;

        IsBusy = true;
        var success = await _api.CreateCategoryAsync(NewCategoryName);
        IsBusy = false;

        if (success)
        {
            NewCategoryName = "";
            OnPropertyChanged(nameof(NewCategoryName));
            await Load();
        }
        else
        {
            await Shell.Current.DisplayAlert("Error", "Could not add category", "OK");
        }
    }

    private async Task DeleteCategory(int categoryId)
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Delete Category", "Products in this category will become uncategorized. Continue?", "Delete", "Cancel");
        if (!confirm) return;

        IsBusy = true;
        var success = await _api.DeleteCategoryAsync(categoryId);
        IsBusy = false;

        if (success) await Load();
        else await Shell.Current.DisplayAlert("Error", "Could not delete category", "OK");
    }
}
