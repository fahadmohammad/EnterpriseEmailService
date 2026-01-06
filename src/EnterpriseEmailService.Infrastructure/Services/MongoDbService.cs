using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace EnterpriseEmailService.Infrastructure.Services;

public interface IMongoDbService
{
    IMongoCollection<T> GetCollection<T>(string name);
}

public class MongoDbService : IMongoDbService
{
    private readonly IMongoDatabase _database;

    public MongoDbService(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MongoDbConnection");
        var databaseName = configuration["MongoDbSettings:DatabaseName"] ?? "EmailSystemLogs";
        
        var client = new MongoClient(connectionString);
        _database = client.GetDatabase(databaseName);
    }

    public IMongoCollection<T> GetCollection<T>(string name)
    {
        return _database.GetCollection<T>(name);
    }
}
