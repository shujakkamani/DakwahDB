using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Halkah.Models;

[BsonIgnoreExtraElements]
public class AmalType
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string Name { get; set; } = "";
    public string ValueType { get; set; } = "Number"; // Number | Text | Remark | Dropdown
    [BsonSerializer(typeof(StringOrArraySerializer))]
    public string DropdownOptions { get; set; } = ""; // comma-separated, used when ValueType=Dropdown
    public string Status { get; set; } = "Active";
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
}
