using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

// Lets users maintain a device-local pantry and retrieve SQL-backed ingredient
// suggestions while they type.
public partial class PantryView : ContentPage
{
    // Stores pantry details locally so brand, price, and dates stay on the device.
    private readonly PantryService pantry_service = new();

    // Retrieves SQL-backed autocomplete suggestions and image URLs through the API.
    private readonly RecipeApiService _api;

    // Keeps pantry card bindings synchronized with local edits.
    private readonly ObservableCollection<PantryItem> _items;

    // Identifies the newest autocomplete request so stale results cannot replace it.
    private int _searchNumber = 0;
    private List<IngredientSuggestion> _currentSuggestions = [];
    private string? _selectedImageURL;
    private bool _hasLoadedIngredientImages;
    private bool _isLoadingIngredientImages;
    private readonly HashSet<PantryItem> _newlyAddedPantryItems = [];
    private readonly HashSet<Image> _imagesStartedLoading = [];

    // Loads saved pantry items and connects the API used for autocomplete.
    public PantryView(RecipeApiService api)
    {
        _api = api;
        InitializeComponent();
        _items = new ObservableCollection<PantryItem>(pantry_service.Load());
        PantryList.ItemsSource = _items;
        DateEntry.Date = DateTime.Today;
    }

    // Loads missing ingredient images once when the pantry page becomes visible.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadIngredientImagesAsync();
    }

    // Debounces API autocomplete and uses a request generation number so a slow,
    // older response cannot replace suggestions for text the user entered later.
    private async void OnIngredientTextChanged(object? sender, TextChangedEventArgs e)
    {
        ErrorLabel.IsVisible = false;

        // Each edit invalidates in-flight work; check this token after awaits
        // because network requests can complete in a different order than they start.
        _searchNumber++;
        int mySearch = _searchNumber;
        IngredientLoading.IsVisible = false;
        _currentSuggestions.Clear();
        _selectedImageURL = null;

        // Avoid sending broad, low-value queries for very short text.
        string text = ReadBox(IngredientEntry);
        if (text.Length < 2)
        {
            ShowSuggestions([]);
            return;
        }

        // Wait briefly so a quick sequence of keystrokes results in one API request.
        await Task.Delay(300);

        if (mySearch != _searchNumber) return;

        SuggestionPanel.IsVisible = false;
        IngredientLoading.IsVisible = true;

        try
        {
            List<IngredientSuggestion> names =
                await _api.SearchIngredientsAsync(text);
            if (mySearch != _searchNumber) return;

            _currentSuggestions = names;

            // Hide exact input and existing pantry items, then cap the displayed choices at five.
            var suggestions = new List<IngredientSuggestion>();
            foreach (IngredientSuggestion suggestion in names)
            {
                if (suggestions.Count < 5 &&
                    !string.Equals(
                        suggestion.IngredientName,
                        text,
                        StringComparison.OrdinalIgnoreCase) &&
                    !IsInPantry(suggestion.IngredientName))
                {
                    suggestions.Add(suggestion);
                }
            }
            ShowSuggestions(suggestions);
        }
        catch (Exception)
        {
            if (mySearch != _searchNumber) return;

            // Keep the entry usable and show feedback when autocomplete is unavailable.
            ShowSuggestions([]);
            ShowError("Couldn't load suggestions, check your internet.");
        }
        finally
        {
            if (mySearch == _searchNumber)
            {
                IngredientLoading.IsVisible = false;
            }
        }
    }

    // Updates the suggestion list and hides its panel when there are no matches.
    private void ShowSuggestions(List<IngredientSuggestion> suggestions)
    {
        IngredientLoading.IsVisible = false;
        BindableLayout.SetItemsSource(SuggestionList, suggestions);
        SuggestionPanel.IsVisible = suggestions.Count > 0;
    }

    // Applies a selected suggestion and moves focus to the next pantry field.
    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Label { BindingContext: IngredientSuggestion suggestion })
        {
            return;
        }

        // Setting Text starts another autocomplete request; advance the token to ignore it.
        IngredientEntry.Text = suggestion.IngredientName;

        _searchNumber++;
        _selectedImageURL = suggestion.ImageURL;
        ShowSuggestions([]);

        BrandEntry.Focus(); // moves the cursor to the brand box
    }

    // Validates the form, adds the item to the bound list, and persists pantry
    // details on-device; only ingredient names are sent to the API for lookups.
    private void OnAddClicked(object? sender, EventArgs e)
    {
        string name = ReadBox(IngredientEntry);

        if (name.Length == 0)
        {
            ShowError("Enter an ingredient name first.");
            return;
        }

        if (IsInPantry(name))
        {
            ShowError(name + " is already in your pantry.");
            return;
        }

        if (!TryReadPrice(out double price))
        {
            ShowError("Enter the price as a number, like 2.50.");
            return;
        }

        // Prefer the selected suggestion's image, then use a matching current suggestion if available.
        string? imageURL = _selectedImageURL ??
            _currentSuggestions.FirstOrDefault(suggestion =>
                string.Equals(
                    suggestion.IngredientName,
                    name,
                    StringComparison.OrdinalIgnoreCase))
                ?.ImageURL;
        var newItem = new PantryItem
        {
            Name = name,
            Brand = ReadBox(BrandEntry),
            Price = price,
            Date = DateEntry.Date ?? DateTime.Today,
            ImageURL = imageURL
        };
        _newlyAddedPantryItems.Add(newItem);
        _items.Add(newItem);

        if (!TrySave()) return;

        // Reset the form after the item has been saved successfully.
        IngredientEntry.Text = "";
        BrandEntry.Text = "";
        PriceEntry.Text = "";
        DateEntry.Date = DateTime.Today;
        IngredientEntry.Focus();
    }

    // Removes the pantry item associated with the tapped card button and saves the change.
    private void OnRemoveClicked(object? sender, EventArgs e)
    {
        var button = (Button)sender!;
        var item = (PantryItem)button.BindingContext;
        _items.Remove(item);
        TrySave();
    }

    // Checks names without regard to capitalization to prevent duplicate pantry entries.
    private bool IsInPantry(string name)
    {
        foreach (PantryItem item in _items)
        {
            if (item.Name.ToLower() == name.ToLower()) return true;
        }
        return false;
    }

    // Treats an empty optional price as zero and rejects invalid or negative values.
    private bool TryReadPrice(out double price)
    {
        price = 0;
        string text = ReadBox(PriceEntry).Replace("$", "");

        // Price is optional, so an empty field represents zero.
        if (text == "") return true;

        // TryParse reports invalid input without throwing while the user is editing.
        if (!double.TryParse(text, out price)) return false;

        return price >= 0;
    }

    // Saves the current collection and gives the user feedback if local storage fails.
    private bool TrySave()
    {
        try
        {
            pantry_service.Save(_items);
            ErrorLabel.IsVisible = false;
            return true;
        }
        catch (Exception)
        {
            ShowError("Your pantry couldn't be saved. Please try again.");
            return false;
        }
    }

    // Normalizes an empty or whitespace-padded entry before validation and saving.
    private string ReadBox(Entry box)
    {
        if (box.Text == null) return "";
        return box.Text.Trim();
    }

    // Displays validation or storage feedback beside the pantry form.
    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }

    // Starts the entrance animation when a newly added item receives its binding.
    private async void OnPantryCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimatePantryCardIfNeededAsync(sender as VisualElement);
    }

    // Starts the entrance animation when a pantry card enters the visual tree.
    private async void OnPantryCardLoaded(object? sender, EventArgs e)
    {
        await AnimatePantryCardIfNeededAsync(sender as VisualElement);
    }

    // Animates each newly added card once, not every existing card on refresh.
    private async Task AnimatePantryCardIfNeededAsync(VisualElement? card)
    {
        if (card?.BindingContext is not PantryItem item ||
            card.Handler is null ||
            !_newlyAddedPantryItems.Remove(item))
        {
            return;
        }

        await ViewAnimations.FadeScaleInAsync(card, initialScale: 0.985);
    }

    // Keeps the fallback tile visible until an ingredient image has loaded successfully.
    private async void OnPantryImagePropertyChanged(
        object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not Image image)
        {
            return;
        }

        if (e.PropertyName == nameof(Image.Source))
        {
            _imagesStartedLoading.Remove(image);
            image.Opacity = 0;
            return;
        }

        if (e.PropertyName != nameof(Image.IsLoading))
        {
            return;
        }

        if (image.IsLoading)
        {
            _imagesStartedLoading.Add(image);
            image.Opacity = 0;
        }
        else if (_imagesStartedLoading.Remove(image))
        {
            await ViewAnimations.FadeInAsync(image);
        }
    }

    // Requests images only for entries missing a valid URL, in one API call.
    // Successful URLs are added to the local pantry file for later launches.
    private async Task LoadIngredientImagesAsync()
    {
        if (_hasLoadedIngredientImages || _isLoadingIngredientImages)
        {
            return;
        }

        List<PantryItem> itemsMissingImages = _items
            .Where(item => !item.HasValidImageURL)
            .ToList();
        if (itemsMissingImages.Count == 0)
        {
            _hasLoadedIngredientImages = true;
            return;
        }

        _isLoadingIngredientImages = true;
        try
        {
            Dictionary<string, string?> imageUrls =
                await _api.GetIngredientImageUrlsAsync(
                    itemsMissingImages.Select(item => item.Name));
            bool updated = false;
            foreach (PantryItem item in itemsMissingImages)
            {
                if (imageUrls.TryGetValue(item.Name, out string? imageURL) &&
                    !string.IsNullOrWhiteSpace(imageURL))
                {
                    item.ImageURL = imageURL;
                    updated = true;
                }
            }

            if (updated)
            {
                TrySave();
            }

            _hasLoadedIngredientImages = true;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or
                JsonException or
                InvalidDataException or
                OperationCanceledException)
        {
            Console.Error.WriteLine(
                $"[PantryPal] Pantry ingredient images could not be loaded: {exception}");
        }
        finally
        {
            _isLoadingIngredientImages = false;
        }
    }
}
