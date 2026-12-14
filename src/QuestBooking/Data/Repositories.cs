using QuestBooking.Models;
using Microsoft.EntityFrameworkCore;

namespace QuestBooking.Data;

/// <summary>Загальний репозиторій для простих CRUD-операцій.</summary>
public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id);
    Task<List<T>> GetAllAsync();
    Task AddAsync(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(T entity);
}

public interface ISessionRepository
{
    Task<GameSession?> GetByIdAsync(int id);
    Task<List<GameSession>> GetAllAsync();
    Task<List<GameSession>> GetByRoomAndDateAsync(int roomId, DateTime date);
    Task<List<GameSession>> GetByGameMasterAndDateAsync(int gameMasterId, DateTime date);
    Task<bool> AnyForRoomAsync(int roomId);
    Task<bool> AnyForGameMasterAsync(int gameMasterId);
    Task AddAsync(GameSession session);
    Task UpdateAsync(GameSession session);
    Task DeleteAsync(GameSession session);
}

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(int id);
    Task<List<Booking>> GetAllAsync();
    Task<int> CountActiveForSessionAsync(int sessionId);
    Task<List<Booking>> GetActiveByPlayerAsync(int playerId);
    Task<List<Booking>> GetByPlayerAsync(int playerId);
    Task AddAsync(Booking booking);
    Task UpdateAsync(Booking booking);
}

public class EfRepository<T> : IRepository<T> where T : class
{
    private readonly QuestDbContext _db;
    public EfRepository(QuestDbContext db) => _db = db;

    public Task<T?> GetByIdAsync(int id) => _db.Set<T>().FindAsync(id).AsTask();
    public Task<List<T>> GetAllAsync() => _db.Set<T>().AsNoTracking().ToListAsync();
    public async Task AddAsync(T entity) { _db.Add(entity); await _db.SaveChangesAsync(); }
    public async Task UpdateAsync(T entity) { _db.Update(entity); await _db.SaveChangesAsync(); }
    public async Task DeleteAsync(T entity) { _db.Remove(entity); await _db.SaveChangesAsync(); }
}

public class SessionRepository : ISessionRepository
{
    private readonly QuestDbContext _db;
    public SessionRepository(QuestDbContext db) => _db = db;

    private IQueryable<GameSession> Full => _db.Sessions
        .Include(s => s.Room).Include(s => s.GameMaster)
        .Include(s => s.Bookings).ThenInclude(b => b.Player);

    public Task<GameSession?> GetByIdAsync(int id) => Full.FirstOrDefaultAsync(s => s.Id == id);

    public Task<List<GameSession>> GetAllAsync() => Full.OrderBy(s => s.StartTime).ToListAsync();

    public Task<List<GameSession>> GetByRoomAndDateAsync(int roomId, DateTime date) =>
        _db.Sessions.AsNoTracking()
            .Where(s => s.RoomId == roomId && s.StartTime >= date.Date && s.StartTime < date.Date.AddDays(1))
            .ToListAsync();

    public Task<List<GameSession>> GetByGameMasterAndDateAsync(int gameMasterId, DateTime date) =>
        _db.Sessions.AsNoTracking()
            .Where(s => s.GameMasterId == gameMasterId && s.StartTime >= date.Date && s.StartTime < date.Date.AddDays(1))
            .ToListAsync();

    public Task<bool> AnyForRoomAsync(int roomId) => _db.Sessions.AnyAsync(s => s.RoomId == roomId);
    public Task<bool> AnyForGameMasterAsync(int gameMasterId) => _db.Sessions.AnyAsync(s => s.GameMasterId == gameMasterId);

    public async Task AddAsync(GameSession session) { _db.Sessions.Add(session); await _db.SaveChangesAsync(); }

    public async Task UpdateAsync(GameSession session)
    {
        var tracked = await _db.Sessions.FindAsync(session.Id);
        if (tracked is null) return;
        _db.Entry(tracked).CurrentValues.SetValues(session);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(GameSession session)
    {
        var tracked = await _db.Sessions.FindAsync(session.Id);
        if (tracked is null) return;
        _db.Sessions.Remove(tracked);
        await _db.SaveChangesAsync();
    }
}

public class BookingRepository : IBookingRepository
{
    private readonly QuestDbContext _db;
    public BookingRepository(QuestDbContext db) => _db = db;

    private IQueryable<Booking> Full => _db.Bookings
        .Include(b => b.Player)
        .Include(b => b.Session).ThenInclude(s => s!.Room);

    public Task<Booking?> GetByIdAsync(int id) => Full.FirstOrDefaultAsync(b => b.Id == id);

    public Task<List<Booking>> GetAllAsync() => Full.OrderByDescending(b => b.CreatedAt).ToListAsync();

    public Task<int> CountActiveForSessionAsync(int sessionId) =>
        _db.Bookings.CountAsync(b => b.SessionId == sessionId && b.Status == BookingStatus.Active);

    public Task<List<Booking>> GetActiveByPlayerAsync(int playerId) =>
        Full.Where(b => b.PlayerId == playerId && b.Status == BookingStatus.Active).ToListAsync();

    public Task<List<Booking>> GetByPlayerAsync(int playerId) =>
        Full.Where(b => b.PlayerId == playerId).OrderBy(b => b.Session!.StartTime).ToListAsync();

    public async Task AddAsync(Booking booking) { _db.Bookings.Add(booking); await _db.SaveChangesAsync(); }
    public async Task UpdateAsync(Booking booking) { _db.Bookings.Update(booking); await _db.SaveChangesAsync(); }
}
