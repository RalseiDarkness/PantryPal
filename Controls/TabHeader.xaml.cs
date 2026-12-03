namespace PantryPal.Controls;

// Reusable custom navigation header that highlights the active tab and routes
// button taps through Shell.

public partial class TabHeader : ContentView
{
    // Initializes the header's buttons and title label.
    public TabHeader()
    {
        InitializeComponent();
    }

    // Each page sets this in XAML: <controls:TabHeader PageTitle="My Pantry" />


    // Updates the page title and highlights the tab whose label matches it.
    public string PageTitle
    {
        get => TitleLabel.Text;
        set
        {
            TitleLabel.Text = value;

            foreach (Button button in new[] { FavoritesButton, RecipesButton, PantryButton })
            {
                bool selected = button.Text == value;
                button.BackgroundColor = selected ? (Color)Application.Current!.Resources["PantryCard"] : Colors.Transparent;
                button.TextColor = (Color)Application.Current!.Resources[selected ? "PantryText" : "PantryMutedText"];
            }
        }
    }

    // Controls whether the shared brand mark appears in this header.
    public bool ShowLogo
    {
        get => BrandLogo.IsVisible;
        set => BrandLogo.IsVisible = value;
    }

    // Navigates to the route associated with the tab that was tapped.
    private async void OnTabClicked(object? sender, EventArgs e)
    {
        var route = (string)((Button)sender!).CommandParameter;

        await Shell.Current.GoToAsync($"//{route}");
    }
}
