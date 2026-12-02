using System.Globalization;

namespace HousingBoard;

internal static class HousingRoute
{
    internal static string? Command(string world, string district, int ward, int plot)
    {
        if (world.Length == 0 || !world.All(char.IsAsciiLetter) || ward is < 0 or >= 30 || plot is < 0 or >= 60)
            return null;

        var destination = district switch
        {
            "Mist" => "mist",
            "The Lavender Beds" or "Lavender Beds" => "lavender",
            "The Goblet" or "Goblet" => "goblet",
            "Shirogane" => "shirogane",
            "Empyreum" or "The Empyreum" => "empyreum",
            _ => null
        };
        return destination == null ? null
            : string.Create(CultureInfo.InvariantCulture, $"/li {world} {destination} {ward + 1} {plot + 1}");
    }
}
