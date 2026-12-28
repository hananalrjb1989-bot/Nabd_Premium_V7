using Nabd.Domain;
namespace Nabd.Application;
public class State {
 public List<Room> Rooms {get;set;}=new(); public List<Message> Messages {get;set;}=new(); public List<LivePost> Posts {get;set;}=new(); public List<LiveUpdate> Updates {get;set;}=new(); public List<Poll> Polls {get;set;}=new();
}
public interface IStore { State Data {get;} object Gate {get;} void Save(); }
