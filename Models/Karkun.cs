using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Halkah.Models;

[BsonIgnoreExtraElements]
public class Karkun
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string MohalaId { get; set; } = "";
    public string MohalaName { get; set; } = "";
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public string PhoneNo { get; set; } = "";
    public string Address { get; set; } = "";
    public string Location { get; set; } = "";
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "User";
    public string Status { get; set; } = "Active";
    public string Category { get; set; } = "";
    public string Pengalaman { get; set; } = "";
    public string MarriedStatus { get; set; } = "";
    public int WifeCount { get; set; }
    public List<string> PengalamanMasuratList { get; set; } = new();
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
}
