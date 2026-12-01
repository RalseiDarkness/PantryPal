using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

/// Lets users maintain a device-local pantry and retrieve SQL-backed ingredient
/// suggestions while they type.
public partial class PantryView : ContentPage
{
    // saves and loads pantry.json on this device
    private readonly PantryService pantry_service = new();

    // asks api for ingredient names from the database
    private readonly RecipeApiService _api;

    // the items on screen
    private readonly ObservableCollection<PantryItem> _items;

    // goes up by 1 every time the search box changes
    // a search only shows its results if no newer search started while it was waiting
    private int _searchNumber = 0;
    private List<IngredientSuggestion> _currentSuggestions = [];
    private string? _selectedImageURL;
    private bool _hasLoadedIngredientImages;
    private bool _isLoadingIngredientImages;
    private readonly HashSet<PantryItem> _newlyAddedPantryItems = [];
    private readonly HashSet<Image> _imagesStartedLoading = [];

    // constructor, runs once when first opened
    ///Loads the local pantry and connects the API used for autocomplete.
    public PantryView(RecipeApiService api)
    {
        _api = api;
        InitializeComponent();
        _items = new ObservableCollection<PantryItem>(pantry_service.Load()); // loads the saved items
        PantryList.ItemsSource = _items; // connects the list to the screen list
        DateEntry.Date = DateTime.Today; // default date is today
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadIngredientImagesAsync();
    }

    // runs on every change in the search box, asks the database for matching names
    // async void is okay because it is an event handler
    private async void OnIngredientTextChanged(object? sender, TextChangedEventArgs e)
    {
        ErrorLabel.IsVisible = false;

        // this search gets the next number
        _searchNumber++;
        int mySearch = _searchNumber;
        IngredientLoading.IsVisible = false;
        _currentSuggestions.Clear();
        _selectedImageURL = null;

        // wait for 2 letters
        string text = ReadBox(IngredientEntry);
        if (text.Length < 2)
        {
            ShowSuggestions([]);
            return;
        }

        // waits until typing pauses, otherwise every letter would be its own search
        await Task.Delay(300);

        if (mySearch != _searchNumber) return; // the user kept typing, a newer search takes over

        SuggestionPanel.IsVisible = false;
        IngredientLoading.IsVisible = true;

        try
        {
            List<IngredientSuggestion> names =
                await _api.SearchIngredientsAsync(text);
            if (mySearch != _searchNumber) return; // the user typed more while this one was loading

            _currentSuggestions = names;

            // leaves out what is already typed and what is already in the pantry, then keeps 5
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

            // no internet, the api is down, or it took too long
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

    // puts the suggestions in the box, hides it when there are none
    private void ShowSuggestions(List<IngredientSuggestion> suggestions)
    {
        IngredientLoading.IsVisible = false;
        BindableLayout.SetItemsSource(SuggestionList, suggestions);
        SuggestionPanel.IsVisible = suggestions.Count > 0;
    }

    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Label { BindingContext: IngredientSuggestion suggestion })
        {
            return;
        }

        // puts the tapped name in the search box
        IngredientEntry.Text = suggestion.IngredientName;

        // setting Text started a new search, bumping the number makes it skip its results
        _searchNumber++;
        _selectedImageURL = suggestion.ImageURL;
        ShowSuggestions([]);

        BrandEntry.Focus(); // moves the cursor to the brand box
    }

    private void OnAddClicked(object? sender, EventArgs e)
    {
        // the typed name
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

        // makes the new item and adds it to the list on screen
        // ?? DateTime.Today means use today if no date was picked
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

        // clears the boxes for the next item
        IngredientEntry.Text = "";
        BrandEntry.Text = "";
        PriceEntry.Text = "";
        DateEntry.Date = DateTime.Today;
        IngredientEntry.Focus();
    }

    private void OnRemoveClicked(object? sender, EventArgs e)
    {
        // sender is the X button that was clicked, its BindingContext is the item on that row
        var button = (Button)sender!;
        var item = (PantryItem)button.BindingContext;
        _items.Remove(item);
        TrySave();
    }

    // true if the pantry already has this name
    // ToLower makes both lowercase so capitals don't matter
    private bool IsInPantry(string name)
    {
        foreach (PantryItem item in _items)
        {
            if (item.Name.ToLower() == name.ToLower()) return true;
        }
        return false;
    }

    // reads the price box, gives false if it isn't a real price
    // out means this method hands the price back through the price variable
    private bool TryReadPrice(out double price)
    {
        price = 0;
        string text = ReadBox(PriceEntry).Replace("$", ""); // removes the $

        // the price is optional so a blank box counts as 0
        if (text == "") return true;

        // TryParse gives false instead of crashing when the text isn't a number
        if (!double.TryParse(text, out price)) return false;

        // no negative prices
        return price >= 0;
    }

    // saves the list, shows an error instead of crashing if the file can't be written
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

    // gets the text from a box without spaces at the ends
    // a box nobody has typed in has null instead of text, calling Trim on null crashes, so give back "" instead
    private string ReadBox(Entry box)
    {
        if (box.Text == null) return "";
        return box.Text.Trim();
    }

    // shows a red message under the add box
    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }

    private async void OnPantryCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimatePantryCardIfNeededAsync(sender as VisualElement);
    }

    private async void OnPantryCardLoaded(object? sender, EventArgs e)
    {
        await AnimatePantryCardIfNeededAsync(sender as VisualElement);
    }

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
