using Xunit;
using Nabd.Domain;
using Nabd.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;

public class UnitTests {
 [Theory] [InlineData(null)] [InlineData("")] [InlineData("   ")]
 public void RejectEmpty(string? text) => Assert.False(Rules.Valid(text));
 [Theory] [InlineData(1,true)] [InlineData(2000,true)] [InlineData(2001,false)]
 public void LengthBoundary(int n,bool expected) => Assert.Equal(expected,Rules.Valid(new string('a',n)));
 [Fact] public void Membership() {
  var store=new MemoryStore(); store.Data.Rooms.Add(new Room("r","test",new[]{"test1"}));
  var chat=new Chat(store,null!); // Member does not access the hub.
  Assert.True(chat.Member("r","test1")); Assert.False(chat.Member("r","test2")); Assert.False(chat.Member("unknown","test1"));
 }
 private sealed class MemoryStore:IStore { public State Data {get;}=new(); public object Gate {get;}=new(); public void Save(){} }
}
public class IntegrationTests {
 [Fact] public async Task SignalRDeliveryAndDeduplication() {
  using var http=new HttpClient { BaseAddress=new Uri("http://localhost:5080"),Timeout=TimeSpan.FromSeconds(15)};
  async Task<string> Login(string name){using var response=await http.PostAsJsonAsync("/api/v1/auth/login",new{username=name,password="Nabd123!"});response.EnsureSuccessStatusCode();return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;}
  var t1=await Login("test1");var t2=await Login("test2");
  http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",t1);
  using var created=await http.PostAsJsonAsync("/api/v1/rooms",new{name="AutoTest-"+Guid.NewGuid()});created.EnsureSuccessStatusCode();
  var room=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
  HubConnection Connect(string token)=>new HubConnectionBuilder().WithUrl("http://localhost:5080/hubs/nabd",o=>o.AccessTokenProvider=()=>Task.FromResult<string?>(token)).Build();
  await using var sender=Connect(t1);await using var receiver=Connect(t2);
  var id=Guid.NewGuid().ToString();var received=new TaskCompletionSource<Message>(TaskCreationOptions.RunContinuationsAsynchronously);int count=0;
  using var subscription=receiver.On<Message>("MessageReceived",m=>{if(m.ClientId==id){Interlocked.Increment(ref count);received.TrySetResult(m);}});
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
  await sender.StartAsync(ct);await receiver.StartAsync(ct);await sender.InvokeAsync("JoinRoom",room,ct);await receiver.InvokeAsync("JoinRoom",room,ct);
  var first=await sender.InvokeAsync<Message>("SendMessage",room,id,"Automated test",ct);
  var delivered=await received.Task.WaitAsync(TimeSpan.FromSeconds(10));Assert.Equal(first.Id,delivered.Id);Assert.Equal(room,delivered.RoomId);Assert.Equal("Automated test",delivered.Text);
  var retry=await sender.InvokeAsync<Message>("SendMessage",room,id,"Automated test",ct);Assert.Equal(first.Id,retry.Id);
  await Task.Delay(1000,ct);Assert.Equal(1,Volatile.Read(ref count));
  var history=await http.GetFromJsonAsync<Message[]>($"/api/v1/rooms/{room}/messages?limit=50",ct);Assert.Single(history!.Where(m=>m.ClientId==id));
 }
}
