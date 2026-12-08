using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using PantryPal.Models;
using System;

namespace PantryPal.PageViews;


// the cook along page, shows each step of the recipe on its own card

public partial class CookingStepsView : ContentPage
{
    // the recipe being cooked
    private readonly RecipeSearchResult _recipe;

    // runs when the page is made, builds one card per step in c# code
    public CookingStepsView(RecipeSearchResult recipe)
    {
        InitializeComponent();

        _recipe = recipe;

        RecipeTitle.Text = recipe.Title;

        // turn the html instructions into plain steps
        var steps = recipe.GetInstructionSteps();

        // no steps, show the no instructions message instead
        NoInstructionsLabel.IsVisible = steps.Count == 0;
        StepsLayout.IsVisible = steps.Count > 0;

        // make a card for each step, same as writing a Border with two Labels in xaml
        for (var index = 0; index < steps.Count; index++)
        {
            // the orange "Instruction 1" heading
            // SetDynamicResource uses a color from Colors.xaml
            var instructionHeading = new Label
            {
                Text = $"Instruction {index + 1}",
                FontSize = 16,
                FontFamily = "OpenSansSemibold"
            };
            instructionHeading.SetDynamicResource(
                Label.TextColorProperty,
                "PantryOrange");

            // the step text, WordWrap lets long steps go onto more lines
            var instructionText = new Label
            {
                Text = steps[index],
                FontSize = 17,
                LineBreakMode = LineBreakMode.WordWrap
            };
            instructionText.SetDynamicResource(
                Label.TextColorProperty,
                "PantryText");

            // stack the heading on top of the text, inside a rounded card
            var instructionContent = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { instructionHeading, instructionText }
            };

            var instructionCard = new Border
            {
                Padding = 18,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle
                {
                    CornerRadius = 14
                },
                Content = instructionContent
            };

            instructionCard.SetDynamicResource(
                Border.BackgroundColorProperty,
                "PantryCard");

            // put the card on the page
            StepsLayout.Children.Add(instructionCard);
        }

        // only show the source button if the link is a real http or https web address
        SourceButton.IsVisible =
            Uri.TryCreate(recipe.SourceUrl, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps);
    }

    // opens the original recipe website in the browser, checks the link first
    private async void OnSourceClicked(object? sender, EventArgs e)
    {
        if (Uri.TryCreate(_recipe.SourceUrl, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps))
        {
            await Launcher.OpenAsync(uri);
        }
    }

    // PopAsync takes this page off the top and goes back to the recipe page
    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }
}
