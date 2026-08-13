namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

/// <summary>
/// One row of the ratings histogram. <see cref="RatingBucketModel"/> is shared and cannot
/// carry a pixel width, and a ColumnDefinition width cannot be bound, so the bar is drawn
/// as a BoxView whose WidthRequest is computed here.
/// </summary>
public class RatingBarItem
{
    private const double FullBarWidth = 160;

    public RatingBarItem(RatingBucketModel bucket)
    {
        Label = bucket.Label;
        Count = bucket.Count;
        BarWidth = Math.Round(Math.Clamp(bucket.Fraction, 0, 1) * FullBarWidth, 1);
    }

    public string Label { get; }
    public int Count { get; }
    public double BarWidth { get; }
}

[QueryProperty(nameof(Id), "id")]
public class ProductDetailViewModel : BaseViewModel
{
    private readonly ApiService _api;

    public ProductDetailViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(LoadAsync);
        IncreaseQuantityCommand = new Command(() => ChangeQuantity(1));
        DecreaseQuantityCommand = new Command(() => ChangeQuantity(-1));
        AddToCartCommand = AsyncCommand(AddToCartAsync);
        ToggleWishlistCommand = AsyncCommand(ToggleWishlistAsync);
        SubmitReviewCommand = AsyncCommand(SubmitReviewAsync);
        DeleteReviewCommand = AsyncCommand(DeleteReviewAsync);
        MarkHelpfulCommand = AsyncCommand<ReviewModel>(MarkHelpfulAsync);
        OpenProductCommand = AsyncCommand<int>(id => GoToAsync($"productdetail?id={id}"));
    }

    public int Id { get; set; }

    public ICommand LoadCommand { get; }
    public ICommand IncreaseQuantityCommand { get; }
    public ICommand DecreaseQuantityCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand ToggleWishlistCommand { get; }
    public ICommand SubmitReviewCommand { get; }
    public ICommand DeleteReviewCommand { get; }
    public ICommand MarkHelpfulCommand { get; }
    public ICommand OpenProductCommand { get; }

    public ObservableCollection<string> Images { get; } = [];
    public ObservableCollection<ReviewModel> Reviews { get; } = [];
    public ObservableCollection<RatingBarItem> RatingBars { get; } = [];
    public ObservableCollection<ProductModel> Related { get; } = [];
    public ObservableCollection<string> RatingOptions { get; } = ["1", "2", "3", "4", "5"];

    // ---- Product ---------------------------------------------------------------

    private ProductModel? _product;
    public ProductModel? Product
    {
        get => _product;
        private set
        {
            if (!SetProperty(ref _product, value)) return;
            OnPropertyChanged(nameof(HasProduct));
        }
    }

    public bool HasProduct => Product is not null;

    private bool _hasMultipleImages;
    public bool HasMultipleImages
    {
        get => _hasMultipleImages;
        private set => SetProperty(ref _hasMultipleImages, value);
    }

    private int _quantity = 1;
    public int Quantity
    {
        get => _quantity;
        private set => SetProperty(ref _quantity, value);
    }

    private void ChangeQuantity(int delta) => Quantity = Math.Clamp(Quantity + delta, 1, MaxQuantity);

    /// <summary>Never offer more than is in stock, and never more than 99.</summary>
    private int MaxQuantity => Math.Clamp(Product?.Stock ?? 1, 1, 99);

    // ---- Wishlist --------------------------------------------------------------

    private bool _isWishlisted;
    public bool IsWishlisted
    {
        get => _isWishlisted;
        private set
        {
            if (!SetProperty(ref _isWishlisted, value)) return;
            OnPropertyChanged(nameof(WishlistLabel));
        }
    }

    public string WishlistLabel => IsWishlisted ? "♥ In wishlist" : "♡ Add to wishlist";

    // ---- Reviews ---------------------------------------------------------------

    private ReviewSummaryModel? _summary;
    public ReviewSummaryModel? Summary
    {
        get => _summary;
        private set
        {
            if (!SetProperty(ref _summary, value)) return;
            OnPropertyChanged(nameof(HasSummary));
            OnPropertyChanged(nameof(ReviewCountText));
        }
    }

    public bool HasSummary => Summary is not null;
    public string ReviewCountText => Summary?.TotalText ?? "Reviews";

    private bool _hasReviews;
    public bool HasReviews
    {
        get => _hasReviews;
        private set => SetProperty(ref _hasReviews, value);
    }

    private bool _hasRelated;
    public bool HasRelated
    {
        get => _hasRelated;
        private set => SetProperty(ref _hasRelated, value);
    }

    /// <summary>
    /// Id of the review written by the signed-in user, when this session created or edited
    /// it. The token is opaque to the app, so a review written in an earlier session cannot
    /// be recognised on load and the form simply starts in "write" mode.
    /// </summary>
    private int? _myReviewId;
    public int? MyReviewId
    {
        get => _myReviewId;
        private set
        {
            if (!SetProperty(ref _myReviewId, value)) return;
            OnPropertyChanged(nameof(HasMyReview));
            OnPropertyChanged(nameof(SubmitLabel));
        }
    }

    public bool HasMyReview => MyReviewId.HasValue;
    public string SubmitLabel => HasMyReview ? "Update review" : "Submit review";

    private string _selectedRating = "5";
    public string SelectedRating
    {
        get => _selectedRating;
        set => SetProperty(ref _selectedRating, value);
    }

    private string _newComment = "";
    public string NewComment
    {
        get => _newComment;
        set => SetProperty(ref _newComment, value);
    }

    // ---- Loading ---------------------------------------------------------------

    private Task LoadAsync() => RunAsync(async () =>
    {
        var productTask = _api.GetProductAsync(Id);
        var reviewsTask = _api.GetReviewsAsync(Id);
        var wishlistTask = _api.GetWishlistAsync();
        var relatedTask = _api.GetRelatedAsync(Id, 8);

        await Task.WhenAll(productTask, reviewsTask, wishlistTask, relatedTask);

        Product = await productTask;
        if (Product is null)
        {
            ErrorMessage = "This product could not be loaded.";
            return;
        }

        ApplyImages(Product);
        Quantity = Math.Clamp(Quantity, 1, MaxQuantity);

        ApplySummary(await reviewsTask);

        IsWishlisted = (await wishlistTask)?.Any(p => p.Id == Id) ?? false;

        Related.Clear();
        foreach (var product in (await relatedTask) ?? []) Related.Add(product);
        HasRelated = Related.Count > 0;
    }, "Could not load this product.");

    private void ApplyImages(ProductModel product)
    {
        Images.Clear();
        if (product.ImageUrls.Count > 0)
        {
            foreach (var url in product.ImageUrls) Images.Add(url);
        }
        else
        {
            var fallback = product.PrimaryImage;
            if (!string.IsNullOrWhiteSpace(fallback)) Images.Add(fallback);
        }

        HasMultipleImages = Images.Count > 1;
    }

    private void ApplySummary(ReviewSummaryModel? summary)
    {
        Summary = summary;

        Reviews.Clear();
        foreach (var review in summary?.Reviews ?? []) Reviews.Add(review);
        HasReviews = Reviews.Count > 0;

        RatingBars.Clear();
        var buckets = summary?.Buckets ?? [];
        var largest = buckets.Count == 0 ? 0 : buckets.Max(b => b.Count);
        foreach (var bucket in buckets.OrderByDescending(b => b.Stars))
        {
            bucket.Fraction = largest == 0 ? 0 : (double)bucket.Count / largest;
            RatingBars.Add(new RatingBarItem(bucket));
        }
    }

    private async Task ReloadReviewsAsync() => ApplySummary(await _api.GetReviewsAsync(Id));

    // ---- Actions ---------------------------------------------------------------

    private async Task AddToCartAsync()
    {
        var (ok, error) = await _api.AddToCartAsync(Id, Quantity);
        if (!ok)
        {
            await AlertAsync("Cart", error ?? "Could not add that to your cart.");
            return;
        }

        await AlertAsync("Added to cart", $"{Quantity} × {Product?.Name} is now in your cart.");
    }

    private async Task ToggleWishlistAsync()
    {
        var ok = IsWishlisted
            ? await _api.RemoveFromWishlistAsync(Id)
            : await _api.AddToWishlistAsync(Id);

        if (!ok)
        {
            await AlertAsync("Wishlist", "Could not update your wishlist. Please try again.");
            return;
        }

        IsWishlisted = !IsWishlisted;
    }

    private async Task SubmitReviewAsync()
    {
        if (!int.TryParse(SelectedRating, out var rating) || rating is < 1 or > 5)
        {
            await AlertAsync("Review", "Choose a rating between 1 and 5 stars.");
            return;
        }

        var comment = string.IsNullOrWhiteSpace(NewComment) ? null : NewComment.Trim();

        // The API returns no body on success, so the id of a brand-new review is recovered
        // by diffing the reloaded list against the ids that were there before.
        var existingIds = Reviews.Select(r => r.Id).ToHashSet();

        var (ok, error) = MyReviewId is { } reviewId
            ? await _api.UpdateReviewAsync(Id, reviewId, rating, comment)
            : await _api.AddReviewAsync(Id, rating, comment);

        if (!ok)
        {
            await AlertAsync("Review", error ?? "Could not save your review.");
            return;
        }

        var wasNew = MyReviewId is null;
        await ReloadReviewsAsync();

        if (wasNew)
        {
            MyReviewId = Reviews.FirstOrDefault(r => !existingIds.Contains(r.Id))?.Id;
            NewComment = "";
        }

        await AlertAsync("Review", wasNew ? "Thanks for your review." : "Your review has been updated.");
    }

    private async Task DeleteReviewAsync()
    {
        if (MyReviewId is not { } reviewId) return;
        if (!await ConfirmAsync("Delete review", "Remove your review of this product?", "Delete", "Keep")) return;

        if (!await _api.DeleteReviewAsync(Id, reviewId))
        {
            await AlertAsync("Review", "Could not delete your review. Please try again.");
            return;
        }

        MyReviewId = null;
        NewComment = "";
        SelectedRating = "5";
        await ReloadReviewsAsync();
    }

    private async Task MarkHelpfulAsync(ReviewModel? review)
    {
        if (review is null) return;

        if (!await _api.MarkReviewHelpfulAsync(Id, review.Id))
        {
            await AlertAsync("Review", "Could not record that. Please try again.");
            return;
        }

        // ReviewModel does not raise change notifications, so swap in the refreshed instance.
        var index = Reviews.IndexOf(review);
        var summary = await _api.GetReviewsAsync(Id);
        var updated = summary?.Reviews.FirstOrDefault(r => r.Id == review.Id);
        if (index >= 0 && updated is not null) Reviews[index] = updated;
    }
}
