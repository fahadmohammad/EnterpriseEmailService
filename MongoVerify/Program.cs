using MongoDB.Driver;
using MongoDB.Bson;
using System;

Console.WriteLine("Starting connectivity diagnostics...");

// Testing new App User with DEFAULT mechanism
var conn = "mongodb://appuser:apppassword@127.0.0.1:27017/EmailSystemLogs";

Console.WriteLine($"\nTesting: {conn}");
try 
{
    var client = new MongoClient(conn);
    var db = client.GetDatabase("EmailSystemLogs");
    
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
    var result = db.RunCommand<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cts.Token);
    
    Console.WriteLine("SUCCESS.");
} 
catch (Exception ex) 
{
    Console.WriteLine($"FAILURE: {ex.Message}");
}
