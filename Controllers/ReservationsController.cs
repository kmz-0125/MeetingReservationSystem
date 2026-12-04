using MeetingReservationSystem.Data;
using MeetingReservationSystem.Extensions;
using MeetingReservationSystem.Models;
using MeetingReservationSystem.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;


namespace MeetingReservationSystem.Controllers
{
    [Authorize]
    public class ReservationsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        static readonly TimeSpan openTime = new TimeSpan(9, 0, 0);
        static readonly TimeSpan closeTime = new TimeSpan(19, 0, 0);

        public ReservationsController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // 会議室一覧取得
        private async Task<List<SelectListItem>> LoadRoomsAsync()
        {
            var rooms = await _context.Rooms
                .OrderBy(r => r.RoomId)
                .Select(r => new SelectListItem
                {
                    Text = r.RoomName,
                    Value = r.RoomId.ToString()
                })
                .ToListAsync();

            return rooms;
        }

        // 予約時刻の開始時刻、終了時刻、日付またぎのチェック
        private void ValidateReservationTime(DateTime start, DateTime end)
        {
            if (start.TimeOfDay < openTime)
            {
                ModelState.AddModelError("StartTime", "開始時刻は9:00以降を指定してください");
            }

            if (end.TimeOfDay > closeTime)
            {
                ModelState.AddModelError("EndTime", "終了時刻は19:00までを指定してください");
            }

            if (start.Date != end.Date)
            {
                ModelState.AddModelError("EndTime", "日付をまたぐ予約はできません");
            }
        }

        // GET: /Reservations/Index
        public async Task<IActionResult> Index()
        {
            var reservations = await _context.Reservations
                .Include(r => r.Room)
                .Include(r => r.User)
                .OrderBy(r => r.StartTime)
                .ToListAsync();

            return View(reservations);
        }

        // GET: /Reservations/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new CreateReservationViewModel();
            model.Rooms = await LoadRoomsAsync();

            return View(model);
        }

        // POST: /Reservations/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateReservationViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            var userId = _userManager.GetUserId(User);
            if (userId is null) return Challenge();

            // StartTime EndTimeのnullチェック、DateTimeにキャスト
            if (model.StartTime is not DateTime start || model.EndTime is not DateTime end)
            {
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            // 開始・終了時刻の判定
            if (start >= end)
            {
                ModelState.AddModelError("EndTime", "終了時刻は開始時刻より後にしてください");
            }

            ValidateReservationTime(start, end);

            if (!ModelState.IsValid)
            {
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            DateTimeOffset startUtc = TimeHelper.ToUtcFromJst(start);
            DateTimeOffset endUtc = TimeHelper.ToUtcFromJst(end);

            // 会議室のチェック
            var existRoom = await _context.Rooms
                .FirstOrDefaultAsync(r => r.RoomId == model.RoomId);

            if (existRoom == null)
            {
                ModelState.AddModelError("RoomId", "会議室が存在しません");
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            // 予約人数のチェック
            if (model.ParticipantCount > existRoom.Capacity)
            {
                ModelState.AddModelError("ParticipantCount", "予約人数が会議室の定員を超えています。");
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            // 重複チェック
            bool isOverlapped = await _context.Reservations
                .AnyAsync(existing => existing.RoomId == model.RoomId && !existing.IsCancelled && endUtc > existing.StartTime && startUtc < existing.EndTime);

            if (isOverlapped)
            {
                ModelState.AddModelError(string.Empty, "その時間帯は、すでに予約されています");
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            var reservation = new Reservation
            {
                UserId = userId,
                Title = model.Title,
                RoomId = model.RoomId,
                StartTime = startUtc,
                EndTime = endUtc,
                ParticipantCount = model.ParticipantCount,
                Announcement = model.Announcement,
            };

            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            return RedirectToAction("Index");
        }
    }
}
