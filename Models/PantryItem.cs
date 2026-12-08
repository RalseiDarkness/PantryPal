using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Serialization;

namespace PantryPal.Models;

// one ingredient in the pantry, this is what gets saved in pantry.json
public class PantryItem : INotifyPropertyChanged
{
    // the picture link is stored here, ImageURL below reads and writes it
    private string? _imageURL;

    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public double Price { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    // the ingredient's picture link
    // when it changes, tell the screen so the card shows the new picture
    public string? ImageURL
    {
        get => _imageURL;
        set
        {
            if (_imageURL == value)
            {
                return;
            }

            _imageURL = value;
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(nameof(ImageURL)));
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(nameof(HasValidImageURL)));
        }
    }

    // tells the screen when a value changed so it can redraw
    public event PropertyChangedEventHandler? PropertyChanged;

    // [JsonIgnore] means these are only for the screen and don't get saved in the file

    // the name with a capital at the start of each word, "bread crumbs" shows as "Bread Crumbs"
    // only for the screen, the saved Name stays the same so the database still matches it
    [JsonIgnore]
    public string DisplayName
    {
        get { return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(Name); }
    }

    // the line under the name, "No brand" or "Brand: X"
    [JsonIgnore]
    public string BrandLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Brand)) return "No brand";
            return "Brand: " + Brand;
        }
    }

    // the first letter of the name, shown on the tile when there's no picture
    [JsonIgnore]
    public string Initial
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return "?";
            return Name.Trim().Substring(0, 1).ToUpper();
        }
    }

    // true only if the picture link is a real http or https web address
    [JsonIgnore]
    public bool HasValidImageURL
    {
        get
        {
            return Uri.TryCreate(ImageURL, UriKind.Absolute, out var imageUri) &&
                (imageUri.Scheme == Uri.UriSchemeHttp ||
                 imageUri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
