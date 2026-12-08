namespace PantryPal.Controls;

// the header at the top of every page, with the title and the tab buttons
// it's a ContentView so each page can reuse it

public partial class TabHeader : ContentView
{
    public TabHeader()
    {
        InitializeComponent();
    }

    // each page sets this in xaml, like <controls:TabHeader PageTitle="My Pantry" />


    // sets the title and highlights the tab button with the same name
    public string PageTitle
    {
        get => TitleLabel.Text;
        set
        {
            TitleLabel.Text = value;

            // the matching button gets a card background and dark text, the others are see through and grey
            foreach (Button button in new[] { FavoritesButton, RecipesButton, PantryButton })
            {
                bool selected = button.Text == value;
                button.BackgroundColor = selected ? (Color)Application.Current!.Resources["PantryCard"] : Colors.Transparent;
                button.TextColor = (Color)Application.Current!.Resources[selected ? "PantryText" : "PantryMutedText"];
            }
        }
    }

    // shows or hides the logo in the header
    public bool ShowLogo
    {
        get => BrandLogo.IsVisible;
        set => BrandLogo.IsVisible = value;
    }

    // runs when a tab button is pressed
    // CommandParameter holds the page's route name, GoToAsync goes to it
    private async void OnTabClicked(object? sender, EventArgs e)
    {
        var route = (string)((Button)sender!).CommandParameter;

        await Shell.Current.GoToAsync($"//{route}");
    }
}
