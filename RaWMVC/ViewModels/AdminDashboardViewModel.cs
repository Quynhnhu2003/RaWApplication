using RaWMVC.Data.Entities;
namespace RaWMVC.ViewModels;
public sealed class AdminDashboardViewModel
{
 public int Users {get;set;} public int Stories {get;set;} public int Chapters {get;set;} public int Reads {get;set;} public int Likes {get;set;} public int Comments {get;set;} public int Posts {get;set;} public int Replies {get;set;} public int Reports {get;set;} public int Pending {get;set;} public int Approved {get;set;} public int Rejected {get;set;}
 public List<AdminMetric> ReadingActivity {get;set;} = []; public List<AdminMetric> Genres {get;set;} = []; public List<Report> RecentReports {get;set;} = [];
}
public sealed record AdminMetric(string Label,int Count);
