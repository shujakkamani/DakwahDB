using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;

namespace Halkah.Models;

/// <summary>
/// Handles fields stored as either a BSON string or BSON array.
/// Arrays are joined into a comma-separated string on read.
/// Always writes as a string.
/// </summary>
public class StringOrArraySerializer : SerializerBase<string>
{
    public override string Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
    {
        var type = context.Reader.GetCurrentBsonType();
        switch (type)
        {
            case BsonType.String:
                return context.Reader.ReadString();

            case BsonType.Array:
                var items = new List<string>();
                context.Reader.ReadStartArray();
                while (context.Reader.ReadBsonType() != BsonType.EndOfDocument)
                {
                    items.Add(context.Reader.ReadString());
                }
                context.Reader.ReadEndArray();
                return string.Join(",", items);

            case BsonType.Null:
                context.Reader.ReadNull();
                return "";

            default:
                context.Reader.SkipValue();
                return "";
        }
    }

    public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, string value)
    {
        context.Writer.WriteString(value ?? "");
    }
}
