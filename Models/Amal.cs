using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Halkah.Models;

public class Amal
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string MohalaId { get; set; } = "";
    public string MohalaName { get; set; } = "";
    public string AmalTypeId { get; set; } = "";
    public string AmalTypeName { get; set; } = "";
    public DateTime WeekDate { get; set; } = DateTime.UtcNow;
    public string Value { get; set; } = "";
    public string Status { get; set; } = "Active";
    public string PIC { get; set; } = "";
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
}
