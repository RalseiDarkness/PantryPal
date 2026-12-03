using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PantryPal.Models;

// One pantry entry, including optional shopping details.
public class PantryItem : INotifyPropertyChanged
{
    private string? _imageURL;

    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public double Price { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    // Notifies bound pantry cards when the image URL or its validity changes.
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

    // These display-only properties are excluded from the saved pantry JSON.
    // Formats the optional brand line shown beneath an ingredient name.
    [JsonIgnore]
    public string BrandLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Brand)) return "No brand";
            return "Brand: " + Brand;
        }
    }

    // Supplies the fallback tile initial when no valid ingredient image is available.
    [JsonIgnore]
    public string Initial
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return "?";
            return Name.Trim().Substring(0, 1).ToUpper();
        }
    }

    // Allows only absolute HTTP(S) URLs to be used as remote image sources.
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
