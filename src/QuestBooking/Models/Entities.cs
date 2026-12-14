using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuestBooking.Models;

/// <summary>Квест-кімната, у якій проводяться ігри.</summary>
public class Room
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть назву кімнати.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Назва кімнати має містити від 2 до 60 символів.")]
    [Display(Name = "Назва")]
    public string Name { get; set; } = string.Empty;

    [Range(2, 8, ErrorMessage = "Місткість кімнати має бути від 2 до 8 гравців.")]
    [Display(Name = "Місткість, гравців")]
    public int Capacity { get; set; }

    [StringLength(300)]
    [Display(Name = "Опис")]
    public string? Description { get; set; }

    public ICollection<GameSession> Sessions { get; set; } = new List<GameSession>();
}

/// <summary>Ведучий (гейм-майстер), який проводить ігри.</summary>
public class GameMaster
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть ПІБ ведучого.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "ПІБ має містити від 3 до 80 символів.")]
    [Display(Name = "ПІБ")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Вкажіть жанри квестів.")]
    [StringLength(60)]
    [Display(Name = "Жанри")]
    public string Specialization { get; set; } = string.Empty;

    [Required(ErrorMessage = "Вкажіть email.")]
    [EmailAddress(ErrorMessage = "Некоректний формат email.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Range(1, 8, ErrorMessage = "Ліміт ігор на день — від 1 до 8.")]
    [Display(Name = "Макс. ігор на день")]
    public int MaxSessionsPerDay { get; set; } = 4;

    public ICollection<GameSession> Sessions { get; set; } = new List<GameSession>();
}

public enum PlayerCard
{
    [Display(Name = "Без карти")] Standard = 0,
    [Display(Name = "Клубна карта")] ClubCard = 1
}

/// <summary>Гравець квест-центру.</summary>
public class Player
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть ПІБ гравця.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "ПІБ має містити від 3 до 80 символів.")]
    [Display(Name = "ПІБ")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Вкажіть email.")]
    [EmailAddress(ErrorMessage = "Некоректний формат email.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Вкажіть телефон.")]
    [RegularExpression(@"^\+380\d{9}$", ErrorMessage = "Телефон у форматі +380XXXXXXXXX.")]
    [Display(Name = "Телефон")]
    public string Phone { get; set; } = string.Empty;

    [Display(Name = "Клубна карта")]
    public PlayerCard Card { get; set; } = PlayerCard.Standard;

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

/// <summary>Ігровий сеанс квесту за розкладом (збірна команда).</summary>
public class GameSession
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Вкажіть назву квесту.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Назва квесту має містити від 2 до 60 символів.")]
    [Display(Name = "Квест")]
    public string Title { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Оберіть кімнату.")]
    [Display(Name = "Кімната")]
    public int RoomId { get; set; }
    public Room? Room { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Оберіть ведучого.")]
    [Display(Name = "Ведучий")]
    public int GameMasterId { get; set; }
    public GameMaster? GameMaster { get; set; }

    [Display(Name = "Початок")]
    public DateTime StartTime { get; set; }

    [Display(Name = "Тривалість, хв")]
    public int DurationMinutes { get; set; } = 60;

    [Display(Name = "Кількість місць (гравців)")]
    public int MaxParticipants { get; set; } = 10;

    [Range(0, 10000, ErrorMessage = "Ціна має бути від 0 до 10000 грн.")]
    [Display(Name = "Ціна, грн")]
    public decimal Price { get; set; }

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    [NotMapped]
    public DateTime EndTime => StartTime.AddMinutes(DurationMinutes);
}

public enum BookingStatus
{
    [Display(Name = "Активний")] Active = 0,
    [Display(Name = "Скасований")] Cancelled = 1
}

/// <summary>Бронювання місця гравцем на гру.</summary>
public class Booking
{
    public int Id { get; set; }

    public int SessionId { get; set; }
    public GameSession? Session { get; set; }

    public int PlayerId { get; set; }
    public Player? Player { get; set; }

    public DateTime CreatedAt { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal PaidPrice { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Active;
}
