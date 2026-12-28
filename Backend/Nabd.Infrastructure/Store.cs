using Nabd.Application; using Nabd.Domain; using System.Text.Json; using Microsoft.Data.Sqlite;
namespace Nabd.Infrastructure;
public class Store:IStore {
 public object Gate {get;}=new(); public State Data {get;}
 readonly string path=Path.Combine(AppContext.BaseDirectory,"nabd-data.db");
 public Store(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT payload FROM state WHERE id=1";Data=cmd.ExecuteScalar() is string json?JsonSerializer.Deserialize<State>(json)!:new State(); if(Data.Rooms.Count==0){Data.Rooms.Add(new("1","القاعة العامة",Enumerable.Range(1,5).Select(i=>"test"+i).ToArray()));Data.Rooms.Add(new("2","فريق المشروع",new[]{"test1","test2","test3"}));Save();}}
 SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path}.ToString());c.Open();using var cmd=c.CreateCommand();cmd.CommandText="CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY,payload TEXT NOT NULL)";cmd.ExecuteNonQuery();return c;} public void Save(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO state(id,payload) VALUES(1,$p) ON CONFLICT(id) DO UPDATE SET payload=excluded.payload";cmd.Parameters.AddWithValue("$p",JsonSerializer.Serialize(Data));cmd.ExecuteNonQuery();}
}
