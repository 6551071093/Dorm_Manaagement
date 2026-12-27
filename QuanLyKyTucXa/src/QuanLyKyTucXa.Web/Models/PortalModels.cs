namespace QuanLyKyTucXa.Web.Models;
public sealed record DashboardModel(int Students,int Rooms,int Beds,int EmptyBeds,int Pending);
public sealed record TableModel(string Title,string[] Headers,List<string[]> Rows);