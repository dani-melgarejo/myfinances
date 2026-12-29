using System.ComponentModel.DataAnnotations;

namespace ZZApp.Web.Models;

public class EditMarketScheduleViewModel
{
    [Required(ErrorMessage = "La hora de apertura es obligatoria.")]
    [DataType(DataType.Time)]
    [Display(Name = "Apertura (UTC)")]
    public TimeSpan? OpenTimeUtc { get; set; }

    [Required(ErrorMessage = "La hora de cierre es obligatoria.")]
    [DataType(DataType.Time)]
    [Display(Name = "Cierre (UTC)")]
    public TimeSpan? CloseTimeUtc { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
