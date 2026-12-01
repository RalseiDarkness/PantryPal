using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PantryPal.Models;

// one ingredient in the pantry, these are what get saved in pantry.json
/// One pantry entry, including optional shopping details.
public class PantryItem : INotifyPropertyChanged
{
    private string? _imageURL;

    public string Name { get; set; } = "";
    public string? Brand { get; set; } // ? means it can be empty (null)
    public double Price { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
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

    public event PropertyChangedEventHandler? PropertyChanged;

    // the two below are only for showing on screen
    // [JsonIgnore] keeps them out of pantry.json

    // the grey line under the name, like Brand: Kroger
    [JsonIgnore]
    public string BrandLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Brand)) return "No brand";
            return "Brand: " + Brand;
        }
    }

    // the letter shown on the orange tile when an ingredient image is unavailable
    [JsonIgnore]
    public string Initial
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return "?";
            return Name.Trim().Substring(0, 1).ToUpper(); // the first letter, made uppercase
        }
    }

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
