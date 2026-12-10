// FILE: FeatureCard.cs (PAGE DATA). A card for a planned feature.
namespace ANDtr.Web.Models;

// One "what you can do here" card on a role home page; Icon is a name from Helpers/Icons.
public record FeatureCard(string Icon, string Title, string Description);
