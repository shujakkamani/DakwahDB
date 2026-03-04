using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Halkah.Models;

public class Azam
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string MohalaId { get; set; } = "";
    public string MohalaName { get; set; } = "";
    public string KarkunId { get; set; } = "";
    public string KarkunName { get; set; } = "";
    public string TypeOfKeluar { get; set; } = "";
    public string GroupId { get; set; } = "";
    public string Remark { get; set; } = "";
    public string Status { get; set; } = "Active";
    public string PIC { get; set; } = "";
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
}
