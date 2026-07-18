using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Halkah.Models;

public class Mohala
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string HalkahId { get; set; } = "";
    public string HalkahName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Location { get; set; } = "";
    public string Type { get; set; } = "";
    public string Status { get; set; } = "Active";
    public string PIC { get; set; } = "";
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
}
