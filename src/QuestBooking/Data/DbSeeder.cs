using QuestBooking.Models;

namespace QuestBooking.Data;

/// <summary>Початкові дані. Час ігор задається відносно поточної дати, щоб розклад завжди був «у майбутньому».</summary>
public static class DbSeeder
{
    public static void Seed(QuestDbContext db, DateTime now)
    {
        if (db.Rooms.Any()) return;

        var sherlock = new Room { Name = "Бейкер-стріт, 221Б", Capacity = 6, Description = "Детектив у вікторіанському Лондоні" };
        var mine = new Room { Name = "Шахта 13", Capacity = 5, Description = "Хорор, 16+, темрява та актори" };
        var station = new Room { Name = "Орбітальна станція", Capacity = 8, Description = "Науково-фантастичний квест з головоломками" };
        db.Rooms.AddRange(sherlock, mine, station);

        var iryna = new GameMaster { FullName = "Ірина Коваль", Specialization = "Детективи", Email = "koval@questhub.ua", MaxSessionsPerDay = 4 };
        var oleh = new GameMaster { FullName = "Олег Мельник", Specialization = "Хорор", Email = "melnyk@questhub.ua", MaxSessionsPerDay = 3 };
        var marta = new GameMaster { FullName = "Марта Бойко", Specialization = "Пригоди, sci-fi", Email = "boiko@questhub.ua", MaxSessionsPerDay = 4 };
        db.GameMasters.AddRange(iryna, oleh, marta);

        var andrii = new Player { FullName = "Андрій Шевченко", Email = "andrii@mail.ua", Phone = "+380501112233", Card = PlayerCard.Standard };
        var olena = new Player { FullName = "Олена Петренко", Email = "olena@mail.ua", Phone = "+380672223344", Card = PlayerCard.ClubCard };
        var taras = new Player { FullName = "Тарас Гнатюк", Email = "taras@mail.ua", Phone = "+380933334455", Card = PlayerCard.Standard };
        db.Players.AddRange(andrii, olena, taras);

        var tomorrow = now.Date.AddDays(1);

        var diamond = new GameSession { Title = "Справа про зниклий діамант", Room = sherlock, GameMaster = iryna, StartTime = tomorrow.AddHours(11), DurationMinutes = 60, MaxParticipants = 6, Price = 300 };
        var nightShift = new GameSession { Title = "Нічна зміна", Room = mine, GameMaster = oleh, StartTime = tomorrow.AddHours(19), DurationMinutes = 90, MaxParticipants = 2, Price = 250 };
        var library = new GameSession { Title = "Таємниця бібліотеки", Room = sherlock, GameMaster = marta, StartTime = now.Date.AddDays(10).AddHours(12), DurationMinutes = 60, MaxParticipants = 6, Price = 220 };
        // Гра, що починається вже за годину, — для перевірки правила скасування.
        var orbit = new GameSession { Title = "Втеча з орбіти", Room = station, GameMaster = marta, StartTime = now.AddHours(1), DurationMinutes = 45, MaxParticipants = 8, Price = 180 };
        db.Sessions.AddRange(diamond, nightShift, library, orbit);

        db.Bookings.AddRange(
            new Booking { Session = nightShift, Player = taras, CreatedAt = now, PaidPrice = 250 },
            new Booking { Session = orbit, Player = andrii, CreatedAt = now.AddDays(-1), PaidPrice = 180 });

        db.SaveChanges();
    }
}
