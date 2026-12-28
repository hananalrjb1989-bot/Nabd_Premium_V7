namespace Nabd.Domain;
public record Room(string Id,string Name,string[] Members);
public record Message(string Id,string RoomId,long Seq,string SenderId,string SenderName,string Text,DateTime SentAt,string ClientId);
public record LivePost(string Id,string Title,string Owner);
public record LiveUpdate(string PostId,string Text,DateTime SentAt);
public record Poll(string Id,string RoomId,string Question,string[] Options,Dictionary<string,int> Votes);
public static class Rules { public static bool Valid(string? text)=>!string.IsNullOrWhiteSpace(text)&&text.Length<=2000; }
