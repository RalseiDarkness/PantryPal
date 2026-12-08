using PantryPal.Controls;
using PantryPal.Services;

namespace PantryPal.PageViews;

// the welcome page, the logo pops in, the rest fades in one by one, then the logo floats
public partial class HomeView : ContentPage
{
    // goes up by 1 each time a float starts, an old float sees the number changed and stops
    // same trick as _searchNumber on the pantry page
    private int _floatNumber;

    // true after the first time, so the pop in only plays once
    private bool _hasAnimated;

    public HomeView()
    {
        InitializeComponent();
    }

    // runs every time the welcome tab opens
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // the button changes depending on whether the pantry has anything in it
        // ? and : is a short if else
        int count = new PantryService().Load().Count;
        StartButton.Text = count == 0
            ? "Start your pantry"
            : "Start Cooking";

        // the first time, wait for Loaded instead, the page isn't on screen yet so the animation can't run
        if (_hasAnimated)
        {
            StartFloating();
        }
    }

    // runs once the page is really on screen, now the animations can play
    private async void OnPageLoaded(object? sender, EventArgs e)
    {
        if (_hasAnimated)
        {
            return;
        }

        _hasAnimated = true;
        await PlayIntroAsync();
        StartFloating();
    }

    // start the float, it keeps going until the page is left
    private async void StartFloating()
    {
        _floatNumber++;
        await FloatLogoAsync(_floatNumber);
    }

    // runs when you leave the welcome tab, changing the number stops the float
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _floatNumber++;
    }

    // the logo pops in, then the tagline, the cards and the button slide in one after another
    private async Task PlayIntroAsync()
    {
        await ViewAnimations.FadeScaleInAsync(WelcomeLogo, 450, 0.85);
        await ViewAnimations.FadeSlideInAsync(Tagline, 260, 12);
        await ViewAnimations.FadeSlideInAsync(StepCards, 260, 12);
        await ViewAnimations.FadeSlideInAsync(StartButton, 260, 12);

        // just in case an animation got skipped, make sure everything can be seen
        WelcomeLogo.Opacity = 1;
        Tagline.Opacity = 1;
        StepCards.Opacity = 1;
        StartButton.Opacity = 1;
    }

    // moves the logo up a little and back down, over and over
    private async Task FloatLogoAsync(int myFloat)
    {
        while (myFloat == _floatNumber && WelcomeLogo.Handler is not null)
        {
            await WelcomeLogo.TranslateToAsync(0, -6, 1400, Easing.SinInOut);
            await WelcomeLogo.TranslateToAsync(0, 0, 1400, Easing.SinInOut);
        }
    }

    // the main button, goes to the pantry if it's empty, otherwise to find recipes
    private async void OnStartClicked(object? sender, EventArgs e)
    {
        int count = new PantryService().Load().Count;
        string route = count == 0 ? "pantry" : "recipes";
        await Shell.Current.GoToAsync($"//{route}");
    }

    // a step card was tapped, CommandParameter holds the tab's route name
    private async void OnStepTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border card)
        {
            await ViewAnimations.PressAsync(card);
        }

        await Shell.Current.GoToAsync($"//{e.Parameter}");
    }

    // the mouse moved onto a card, it grows a tiny bit
    private async void OnCardPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Border card)
        {
            await ViewAnimations.HoverInAsync(card);
        }
    }

    // the mouse left the card, it shrinks back to normal
    private async void OnCardPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Border card)
        {
            await ViewAnimations.HoverOutAsync(card);
        }
    }
}
