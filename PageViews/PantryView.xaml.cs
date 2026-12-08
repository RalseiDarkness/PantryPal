using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

// the my pantry page, add and remove ingredients
// it shows suggestions from the database while you type
public partial class PantryView : ContentPage
{
    // saves and loads the pantry file on this device, brand price and date never leave the device
    private readonly PantryService pantry_service = new();

    // talks to the api for suggestions and pictures
    private readonly RecipeApiService _api;

    // the list shown on screen, ObservableCollection updates the screen by itself when items change
    private readonly ObservableCollection<PantryItem> _items;

    // goes up by one on every key press, so an old slow search can tell it's out of date
    private int _searchNumber = 0;

    // the last suggestions from the api, and the picture of the one the user tapped
    private List<IngredientSuggestion> _currentSuggestions = [];
    private string? _selectedImageURL;

    // so pictures only load once, and not twice at the same time
    private bool _hasLoadedIngredientImages;
    private bool _isLoadingIngredientImages;

    // items just added, so only those cards animate in
    private readonly HashSet<PantryItem> _newlyAddedPantryItems = [];

    // pictures that are still downloading
    private readonly HashSet<Image> _imagesStartedLoading = [];

    // runs once when the page is made, loads the saved pantry and shows it
    public PantryView(RecipeApiService api)
    {
        _api = api;
        InitializeComponent();
        _items = new ObservableCollection<PantryItem>(pantry_service.Load());
        PantryList.ItemsSource = _items;
        DateEntry.Date = DateTime.Today;
    }

    // runs every time the tab opens, fills in any missing ingredient pictures
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadIngredientImagesAsync();
    }

    // runs on every key press in the ingredient box, shows suggestions from the database
    private async void OnIngredientTextChanged(object? sender, TextChangedEventArgs e)
    {
        ErrorLabel.IsVisible = false;

        // count this search and remember its number
        // after each await we check it, if the user typed again this search is old so we stop
        _searchNumber++;
        int mySearch = _searchNumber;
        IngredientLoading.IsVisible = false;
        _currentSuggestions.Clear();
        _selectedImageURL = null;

        // one letter matches too much, so wait for at least 2
        string text = ReadBox(IngredientEntry);
        if (text.Length < 2)
        {
            ShowSuggestions([]);
            return;
        }

        // wait a moment so fast typing only sends one search
        await Task.Delay(300);

        if (mySearch != _searchNumber) return;

        // hide the old list and show the loading dots
        SuggestionPanel.IsVisible = false;
        IngredientLoading.IsVisible = true;

        try
        {
            List<IngredientSuggestion> names =
                await _api.SearchIngredientsAsync(text);
            if (mySearch != _searchNumber) return;

            _currentSuggestions = names;

            // keep up to 5, skip the exact word typed and things already in the pantry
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

            // no internet or the api is down, the user can still type a name by hand
            ShowSuggestions([]);
            ShowError("Couldn't load suggestions, check your internet.");
        }
        finally
        {
            // finally always runs, hide the loading dots if this is still the newest search
            if (mySearch == _searchNumber)
            {
                IngredientLoading.IsVisible = false;
            }
        }
    }

    // puts the suggestions on screen, hides the box when there are none
    private void ShowSuggestions(List<IngredientSuggestion> suggestions)
    {
        IngredientLoading.IsVisible = false;
        BindableLayout.SetItemsSource(SuggestionList, suggestions);
        SuggestionPanel.IsVisible = suggestions.Count > 0;
    }

    // runs when a suggestion is tapped, puts it in the box and moves to the brand box
    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        // sender is the label that was tapped, its BindingContext is the suggestion behind it
        if (sender is not Label { BindingContext: IngredientSuggestion suggestion })
        {
            return;
        }

        // changing the text starts a new search, so bump the number to cancel it
        IngredientEntry.Text = suggestion.IngredientName;

        _searchNumber++;
        _selectedImageURL = suggestion.ImageURL;
        ShowSuggestions([]);

        BrandEntry.Focus(); // moves the cursor to the brand box
    }

    // runs when + is pressed, checks the boxes, adds the item and saves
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

        // use the picture from the tapped suggestion, or from a suggestion with the same name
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
        // mark it new so its card animates, then add it to the list
        _newlyAddedPantryItems.Add(newItem);
        _items.Add(newItem);

        if (!TrySave()) return;

        // clear the boxes for the next item
        IngredientEntry.Text = "";
        BrandEntry.Text = "";
        PriceEntry.Text = "";
        DateEntry.Date = DateTime.Today;
        IngredientEntry.Focus();
    }

    // runs when a card's remove button is pressed
    // the button's BindingContext is the item on that card
    private void OnRemoveClicked(object? sender, EventArgs e)
    {
        var button = (Button)sender!;
        var item = (PantryItem)button.BindingContext;
        _items.Remove(item);
        TrySave();
    }

    // true if the name is already in the pantry, ToLower so capitals don't matter
    private bool IsInPantry(string name)
    {
        foreach (PantryItem item in _items)
        {
            if (item.Name.ToLower() == name.ToLower()) return true;
        }
        return false;
    }

    // reads the price box, gives back false if it isn't a number or is below 0
    // out means the price gets handed back through the price variable
    private bool TryReadPrice(out double price)
    {
        price = 0;
        string text = ReadBox(PriceEntry).Replace("$", "");

        // price is optional, blank means 0
        if (text == "") return true;

        // TryParse gives false instead of crashing when the text isn't a number
        if (!double.TryParse(text, out price)) return false;

        return price >= 0;
    }

    // saves the pantry, shows an error and gives back false if it didn't work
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

    // shows a red message under the form
    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }

    // these two run when a card gets its item or shows up on screen
    // both try the animation because either one can happen last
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

    // fades in a card only if its item was just added, and only once
    private async Task AnimatePantryCardIfNeededAsync(VisualElement? card)
    {
        // stop if the card has no item, isn't on screen yet, or isn't new
        if (card?.BindingContext is not PantryItem item ||
            card.Handler is null ||
            !_newlyAddedPantryItems.Remove(item))
        {
            return;
        }

        await ViewAnimations.FadeScaleInAsync(card, initialScale: 0.985);
    }

    // keeps a picture invisible until it finishes downloading, then fades it in
    // until then the letter tile behind it shows
    private async void OnPantryImagePropertyChanged(
        object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not Image image)
        {
            return;
        }

        // a new picture link, hide it and start over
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

        // started downloading, stay hidden, finished downloading, fade in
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

    // gets pictures for pantry items that don't have one, all in one api call
    // the links get saved in the pantry file so next time they're already there
    private async Task LoadIngredientImagesAsync()
    {
        // already done, or already running
        if (_hasLoadedIngredientImages || _isLoadingIngredientImages)
        {
            return;
        }

        // only the items with no picture link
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
            // give each item its picture if the api found one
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
        // pictures are extra, so on an internet or data error just print it and keep the letter tiles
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
