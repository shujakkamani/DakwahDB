using MongoDB.Driver;
using Halkah.Models;

namespace Halkah.Services;

public class MongoDbService
{
    private readonly IMongoCollection<Karkun> _karkun;
    private readonly IMongoCollection<HalkahGroup> _halkah;
    private readonly IMongoCollection<Mohala> _mohala;
    private readonly IMongoCollection<Amal> _amal;
    private readonly IMongoCollection<AmalType> _amalType;
    private readonly IMongoCollection<Azam> _azam;

    public MongoDbService(IConfiguration config)
    {
        var client = new MongoClient(config["MongoDB:ConnectionString"]);
        var db = client.GetDatabase(config["MongoDB:DatabaseName"]);
        _karkun = db.GetCollection<Karkun>("Karkun");
        _halkah = db.GetCollection<HalkahGroup>("Halkah");
        _mohala = db.GetCollection<Mohala>("Mohala");
        _amal = db.GetCollection<Amal>("Amal");
        _amalType = db.GetCollection<AmalType>("AmalType");
        _azam = db.GetCollection<Azam>("Azam");
    }

    // Auth
    public async Task<Karkun?> LoginAsync(string username, string passwordHash)
        => await _karkun.Find(k => k.Username == username && k.PasswordHash == passwordHash && k.Status == "Active").FirstOrDefaultAsync();

    public async Task<Karkun?> GetFirstKarkunAsync()
        => await _karkun.Find(Builders<Karkun>.Filter.Empty).FirstOrDefaultAsync();

    public async Task<(bool success, string message, long count)> TestConnectionAsync()
    {
        try
        {
            var count = await _karkun.CountDocumentsAsync(Builders<Karkun>.Filter.Empty);
            return (true, "Connected to MongoDB Atlas!", count);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, 0);
        }
    }

    // Halkah CRUD
    public async Task<List<HalkahGroup>> GetAllHalkahAsync()
        => await _halkah.Find(_ => true).ToListAsync();

    public async Task AddHalkahAsync(HalkahGroup h) => await _halkah.InsertOneAsync(h);
    public async Task UpdateHalkahAsync(HalkahGroup h) => await _halkah.ReplaceOneAsync(x => x.Id == h.Id, h);
    public async Task DeleteHalkahAsync(string id) => await _halkah.DeleteOneAsync(x => x.Id == id);

    // Mohala CRUD
    public async Task<List<Mohala>> GetAllMohalaAsync()
        => await _mohala.Find(_ => true).ToListAsync();

    public async Task AddMohalaAsync(Mohala m) => await _mohala.InsertOneAsync(m);
    public async Task UpdateMohalaAsync(Mohala m) => await _mohala.ReplaceOneAsync(x => x.Id == m.Id, m);
    public async Task DeleteMohalaAsync(string id) => await _mohala.DeleteOneAsync(x => x.Id == id);

    // Karkun CRUD
    public async Task<List<Karkun>> GetAllKarkunAsync()
        => await _karkun.Find(_ => true).ToListAsync();

    public async Task AddKarkunAsync(Karkun k) => await _karkun.InsertOneAsync(k);
    public async Task UpdateKarkunAsync(Karkun k) => await _karkun.ReplaceOneAsync(x => x.Id == k.Id, k);
    public async Task DeleteKarkunAsync(string id) => await _karkun.DeleteOneAsync(x => x.Id == id);

    // Amal CRUD
    public async Task<List<Amal>> GetAllAmalAsync()
        => await _amal.Find(_ => true).ToListAsync();

    public async Task<List<Amal>> GetAmalByMohalaAsync(string mohalaId)
        => await _amal.Find(a => a.MohalaId == mohalaId).ToListAsync();

    public async Task AddAmalAsync(Amal a) => await _amal.InsertOneAsync(a);
    public async Task UpdateAmalAsync(Amal a) => await _amal.ReplaceOneAsync(x => x.Id == a.Id, a);
    public async Task DeleteAmalAsync(string id) => await _amal.DeleteOneAsync(x => x.Id == id);

    // AmalType CRUD
    public async Task<List<AmalType>> GetAllAmalTypeAsync()
        => await _amalType.Find(_ => true).ToListAsync();

    public async Task AddAmalTypeAsync(AmalType a) => await _amalType.InsertOneAsync(a);
    public async Task UpdateAmalTypeAsync(AmalType a) => await _amalType.ReplaceOneAsync(x => x.Id == a.Id, a);
    public async Task DeleteAmalTypeAsync(string id) => await _amalType.DeleteOneAsync(x => x.Id == id);

    // Azam CRUD
    public async Task<List<Azam>> GetAllAzamAsync()
        => await _azam.Find(_ => true).ToListAsync();

    public async Task<List<Azam>> GetAzamByMohalaAsync(string mohalaId)
        => await _azam.Find(a => a.MohalaId == mohalaId).ToListAsync();

    public async Task AddAzamAsync(Azam a) => await _azam.InsertOneAsync(a);
    public async Task UpdateAzamAsync(Azam a) => await _azam.ReplaceOneAsync(x => x.Id == a.Id, a);
    public async Task DeleteAzamAsync(string id) => await _azam.DeleteOneAsync(x => x.Id == id);
}
