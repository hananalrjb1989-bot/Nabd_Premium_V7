using Nabd.Domain; using Nabd.Application; using Nabd.Infrastructure; using Microsoft.AspNetCore.SignalR; using Microsoft.AspNetCore.Authorization; using Microsoft.AspNetCore.Authentication.JwtBearer; using Microsoft.IdentityModel.Tokens; using System.IdentityModel.Tokens.Jwt; using System.Security.Claims; using System.Text; using System.Collections.Concurrent;
var b = WebApplication.CreateBuilder(args);

var jwtKey = b.Configuration["JwtKey"];

var key = new SymmetricSecurityKey(
    string.IsNullOrWhiteSpace(jwtKey)
        ? System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)
        : Encoding.UTF8.GetBytes(jwtKey)
);
b.Services.AddSingleton<IStore,Store>(); b.Services.AddSingleton<Chat>(); b.Services.AddSignalR(); b.Services.AddResponseCompression(); b.Services.AddProblemDetails(); b.Services.AddCors(o=>o.AddDefaultPolicy(p=>p.WithOrigins("http://localhost:4200","http://127.0.0.1:4200").AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
b.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{o.TokenValidationParameters=new(){ValidateIssuer=false,ValidateAudience=false,ValidateLifetime=true,IssuerSigningKey=key,ValidateIssuerSigningKey=true};o.Events=new(){OnMessageReceived=c=>{if(c.HttpContext.Request.Path.StartsWithSegments("/hubs/nabd") && !string.IsNullOrEmpty(c.Request.Query["access_token"]))c.Token=c.Request.Query["access_token"];return Task.CompletedTask;}};}); b.Services.AddAuthorization();
var loadMode=b.Configuration.GetValue<bool>("LoadTestEnabled") && b.Environment.IsDevelopment();
var loadUsers=Enumerable.Range(1,200).Select(i=>"load"+i).ToArray();
var app=b.Build(); app.UseExceptionHandler(); app.UseResponseCompression(); app.UseCors(); app.UseAuthentication(); app.UseAuthorization();
app.MapGet("/",()=>Results.Ok(new{status="Nabd API running"}));
app.MapPost("/api/v1/auth/login",(Login x)=>{if(!(Enumerable.Range(1,5).Any(i=>x.Username=="test"+i) || (loadMode && loadUsers.Contains(x.Username)))||x.Password!="Nabd123!")return Results.Problem(statusCode:401,title:"Invalid credentials");var t=new JwtSecurityToken(claims:new[]{new Claim(ClaimTypes.NameIdentifier,x.Username),new Claim(ClaimTypes.Name,x.Username)},expires:DateTime.UtcNow.AddHours(8),signingCredentials:new(key,SecurityAlgorithms.HmacSha256));return Results.Ok(new{token=new JwtSecurityTokenHandler().WriteToken(t),userId=x.Username,userName=x.Username});});
var api=app.MapGroup("/api/v1").RequireAuthorization();
if(loadMode) api.MapPost("/loadtest/prepare",(RoomInput x,IStore s,ClaimsPrincipal u)=>{if(UserId(u)!="test1" || string.IsNullOrWhiteSpace(x.Name) || !x.Name.StartsWith("LoadTest-"))return Results.Forbid();lock(s.Gate){var r=new Room(Guid.NewGuid().ToString(),x.Name,loadUsers);s.Data.Rooms.Add(r);s.Save();return Results.Ok(r);}});
api.MapGet("/rooms",(IStore s,ClaimsPrincipal u)=>{lock(s.Gate)return s.Data.Rooms.Where(r=>r.Members.Contains(UserId(u))).ToArray();});
api.MapPost("/rooms",async (RoomInput x,IStore s,ClaimsPrincipal u,IHubContext<NabdHub> hub)=>{Room r;lock(s.Gate){if(string.IsNullOrWhiteSpace(x.Name)||s.Data.Rooms.Any(r=>r.Name==x.Name.Trim()))return Results.Problem(statusCode:400,title:"Invalid or duplicate room");r=new Room(Guid.NewGuid().ToString(),x.Name.Trim(),Enumerable.Range(1,5).Select(i=>"test"+i).ToArray());s.Data.Rooms.Add(r);s.Save();}await hub.Clients.Users(r.Members).SendAsync("RoomCreated",r);return Results.Ok(r);});
api.MapGet("/rooms/{id}/messages",(string id,long? afterSeq,int? limit,IStore s,ClaimsPrincipal u)=>{lock(s.Gate){if(!Member(s,id,UserId(u)))return Results.Forbid();var q=s.Data.Messages.Where(m=>m.RoomId==id).OrderBy(m=>m.Seq);return Results.Ok(afterSeq.HasValue?q.Where(m=>m.Seq>afterSeq).Take(Math.Clamp(limit??50,1,1000)).ToArray():q.TakeLast(Math.Clamp(limit??50,1,1000)).ToArray());}});
api.MapPost("/rooms/{id}/messages",async(string id,SendInput x,Chat chat,ClaimsPrincipal u,HttpContext ctx)=>{try{return Results.Ok(await chat.Send(UserId(u),id,x.ClientId,x.Text));}catch(HubException e){if(e.Message=="429")ctx.Response.Headers["Retry-After"]="5";return Results.Problem(statusCode:e.Message=="429"?429:e.Message=="403"?403:400,title:e.Message);}});
api.MapGet("/posts/live",(IStore s)=>{lock(s.Gate)return s.Data.Posts.ToArray();});
api.MapGet("/polls/{roomId}",(string roomId,IStore s,ClaimsPrincipal u)=>{lock(s.Gate)return Member(s,roomId,UserId(u))?Results.Ok(s.Data.Polls.Where(p=>p.RoomId==roomId).Select(Chat.View).ToArray()):Results.Forbid();});
api.MapGet("/consensus/{roomId}",(string roomId,IStore s,ClaimsPrincipal u)=>{lock(s.Gate){if(!Member(s,roomId,UserId(u)))return Results.Forbid();return Results.Ok(Consensus.Build(s.Data.Messages.Where(m=>m.RoomId==roomId).TakeLast(100)));}});
app.MapHub<NabdHub>("/hubs/nabd"); app.Run();
static string UserId(ClaimsPrincipal u)=>u.FindFirstValue(ClaimTypes.NameIdentifier)!;
static bool Member(IStore s,string id,string user)=>s.Data.Rooms.Any(r=>r.Id==id&&r.Members.Contains(user));
record Login(string Username,string Password); record RoomInput(string Name); record SendInput(string ClientId,string Text);
public class Chat(IStore s,IHubContext<NabdHub> hub){
 readonly Dictionary<string,Queue<DateTime>> rates=new();
 public bool Member(string id,string user){lock(s.Gate)return s.Data.Rooms.Any(r=>r.Id==id&&r.Members.Contains(user));}
 public async Task<Message> Send(string user,string room,string client,string text){Message m;lock(s.Gate){if(!Member(room,user))throw new HubException("403");if(!Rules.Valid(text)||string.IsNullOrWhiteSpace(client))throw new HubException("Invalid message");var old=s.Data.Messages.FirstOrDefault(x=>x.ClientId==client&&x.SenderId==user);if(old!=null)return old; if(!rates.TryGetValue(user,out var q))rates[user]=q=new();var now=DateTime.UtcNow;while(q.Count>0&&now-q.Peek()>=TimeSpan.FromSeconds(5))q.Dequeue();if(q.Count>=5)throw new HubException("429");q.Enqueue(now);m=new(Guid.NewGuid().ToString(),room,s.Data.Messages.Where(x=>x.RoomId==room).Select(x=>x.Seq).DefaultIfEmpty().Max()+1,user,user,text.Trim(),now,client);s.Data.Messages.Add(m);s.Save();}await hub.Clients.Group(room).SendAsync("MessageReceived",m);return m;}
 public static object View(Poll p)=>new{id=p.Id,roomId=p.RoomId,question=p.Question,options=p.Options,counts=p.Options.Select((_,i)=>p.Votes.Values.Count(v=>v==i)).ToArray()};
}
[Authorize] public class NabdHub(IStore s,Chat chat):Hub{
 string User=>Context.UserIdentifier!; void Check(string room){if(!chat.Member(room,User))throw new HubException("403");}
 public Task JoinRoom(string roomId){Check(roomId);return Groups.AddToGroupAsync(Context.ConnectionId,roomId);}
 public Task LeaveRoom(string roomId){Check(roomId);return Groups.RemoveFromGroupAsync(Context.ConnectionId,roomId);}
 public Task<Message> SendMessage(string roomId,string clientId,string text)=>chat.Send(User,roomId,clientId,text);
 public async Task<LivePost> StartLivePost(string title){if(!Rules.Valid(title))throw new HubException("Invalid title");var p=new LivePost(Guid.NewGuid().ToString(),title,User);lock(s.Gate){s.Data.Posts.Add(p);s.Save();}await Clients.All.SendAsync("LivePostStarted",p);await Clients.All.SendAsync("Announcement",title);return p;}
 public async Task JoinLive(string postId){LiveUpdate[] updates;lock(s.Gate){if(!s.Data.Posts.Any(p=>p.Id==postId))throw new HubException("Unknown post");updates=s.Data.Updates.Where(u=>u.PostId==postId).ToArray();}await Groups.AddToGroupAsync(Context.ConnectionId,"live:"+postId);foreach(var u in updates)await Clients.Caller.SendAsync("LiveUpdate",u);}
 public Task LeaveLive(string postId)=>Groups.RemoveFromGroupAsync(Context.ConnectionId,"live:"+postId);
 public async Task PushLiveUpdate(string postId,string text){if(!Rules.Valid(text))throw new HubException("Invalid text");var u=new LiveUpdate(postId,text,DateTime.UtcNow);lock(s.Gate){if(!s.Data.Posts.Any(p=>p.Id==postId&&p.Owner==User))throw new HubException("403");s.Data.Updates.Add(u);s.Save();}await Clients.Group("live:"+postId).SendAsync("LiveUpdate",u);}
 public async Task PollCreate(string roomId,string question,string[] options){Check(roomId);if(!Rules.Valid(question)||options.Length<2||options.Length>6||options.Any(x=>!Rules.Valid(x))||options.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=options.Length)throw new HubException("Invalid poll");var p=new Poll(Guid.NewGuid().ToString(),roomId,question,options,new());lock(s.Gate){s.Data.Polls.Add(p);s.Save();}await Clients.Group(roomId).SendAsync("PollChanged",Chat.View(p));}
 public async Task PollVote(string roomId,string pollId,int option){Check(roomId);object view;lock(s.Gate){var p=s.Data.Polls.Single(x=>x.Id==pollId&&x.RoomId==roomId);if(option<0||option>=p.Options.Length)throw new HubException("Invalid option");if(!p.Votes.TryAdd(User,option))throw new HubException("Already voted");s.Save();view=Chat.View(p);}await Clients.Group(roomId).SendAsync("PollChanged",view);await Clients.User(User).SendAsync("Notice","تم تسجيل صوتك");}
}
public static class Consensus{
 static HashSet<string> Words(string t)=>System.Text.RegularExpressions.Regex.Replace(t.Replace('أ','ا').Replace('إ','ا').Replace('آ','ا').Replace('ة','ه'),@"[\u064B-\u065F]","").Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim('،','.', '؟','!')).Where(x=>x.Length>1&&!new[]{"انا","اقترح","خلينا","بفضل","مناسب","افضل","يوم","على","بالنسبه","الي"}.Contains(x)).ToHashSet();
 public static object Build(IEnumerable<Message> messages){var groups=new List<(string text,HashSet<string> words,HashSet<string> users)>();foreach(var m in messages.Where(m=>new[]{"اقترح","أقترح","خلينا","بفضل","مناسب","أفضل","افضل"}.Any(m.Text.Contains))){var w=Words(m.Text);if(w.Count==0)continue;var days=new[]{"الاحد","الاثنين","الثلاثاء","الاربعاء","الخميس","الجمعه","السبت"};var d=w.Intersect(days).ToHashSet();var i=groups.FindIndex(g=>d.SetEquals(g.words.Intersect(days)) && (d.Count>0 ? g.words.Intersect(w).Any(x=>x.Contains("تسليم")) || g.words.SetEquals(w) : g.words.SetEquals(w)));if(i<0)groups.Add((m.Text,w,new(){m.SenderId}));else groups[i].users.Add(m.SenderId);}return groups.OrderByDescending(g=>g.users.Count).Select(g=>new{text=g.text,support=g.users.Count}).ToArray();}
}
