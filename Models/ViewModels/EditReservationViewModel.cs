using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace MeetingReservationSystem.Models.ViewModels
{
    public class EditReservationViewModel
    {
        public int Id { get; set; }

        [Display(Name = "議題")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "会議室の選択は必要です。")]
        [Display(Name = "会議室")]
        public int RoomId { get; set; }

        [Required(ErrorMessage = "開始時刻の登録は必要です。")]
        [Display(Name = "開始時刻")]
        public DateTime? StartTime { get; set; }

        [Required(ErrorMessage = "終了時刻の登録は必要です。")]
        [Display(Name = "終了時刻")]
        public DateTime? EndTime { get; set; }

        [Required(ErrorMessage = "人数の登録は必要です。")]
        [Display(Name = "予約人数")]
        [Range(1, 8, ErrorMessage = "予約人数は1から8の間で入力してください。")]
        public int ParticipantCount { get; set; }

        [MaxLength(1000)]
        [Display(Name = "連絡事項")]
        public string? Announcement { get; set; }

        public List<SelectListItem> Rooms { get; set; } = new List<SelectListItem>();

        public bool IsStarted { get; set; }
    }
}
