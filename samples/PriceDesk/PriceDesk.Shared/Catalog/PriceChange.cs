using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PriceDesk.Shared.Catalog;

public sealed record PriceChange(string ProductId, long NewPriceCents, long ExpectedVersion, string Note)
{
    public const long MaximumPriceCents = 100_000_000;

    [JsonIgnore]
    public bool IsValid => !string.IsNullOrWhiteSpace(ProductId) && ProductId.Length <= 32
        && NewPriceCents is > 0 and <= MaximumPriceCents && ExpectedVersion > 0
        && !string.IsNullOrWhiteSpace(Note) && Note.Trim().Length is >= 5 and <= 300;

    public PriceChange Normalize() => this with { ProductId = ProductId.Trim(), Note = Note.Trim() };

    public string Fingerprint() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
}
