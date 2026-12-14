using QuestBooking.Models;
using Microsoft.EntityFrameworkCore;

namespace QuestBooking.Data;

public class QuestDbContext : DbContext
{
    public QuestDbContext(DbContextOptions<QuestDbContext> options) : base(options) { }

    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<GameMaster> GameMasters => Set<GameMaster>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<GameSession> Sessions => Set<GameSession>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<GameSession>()
            .HasOne(s => s.Room).WithMany(h => h.Sessions)
            .HasForeignKey(s => s.RoomId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<GameSession>()
            .HasOne(s => s.GameMaster).WithMany(t => t.Sessions)
            .HasForeignKey(s => s.GameMasterId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<GameSession>().Property(s => s.Price).HasColumnType("decimal(10,2)");

        b.Entity<Booking>()
            .HasOne(x => x.Session).WithMany(s => s.Bookings)
            .HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Booking>()
            .HasOne(x => x.Player).WithMany(m => m.Bookings)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
    }
}
