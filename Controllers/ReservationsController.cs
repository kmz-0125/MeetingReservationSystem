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
        private async Task<bool> ValidateReservationAsync(int? id, int roomId, int participantCount, DateTime start, DateTime end)
        {
            DateTimeOffset startUtc = TimeHelper.ToUtcFromJst(start);
            DateTimeOffset endUtc = TimeHelper.ToUtcFromJst(end);

            // 会議室のチェック
            var existRoom = await _context.Rooms
                .FirstOrDefaultAsync(r => r.RoomId == roomId);

            if (existRoom == null)
            {
                ModelState.AddModelError("RoomId", "会議室が存在しません");
                return false;
            }

            // 予約人数のチェック
            if (participantCount > existRoom.Capacity)
            {
                ModelState.AddModelError("ParticipantCount", "予約人数が会議室の定員を超えています。");
            }

            ValidateReservationTime(start, end);

            //重複(DBの予約 existing のうち、existing.Id が、編集中の予約の Id と違うものを対象にする。Create では id が null)
            bool isOverlapped = await _context.Reservations
                .AnyAsync(existing => existing.RoomId == roomId && !existing.IsCancelled && endUtc > existing.StartTime && startUtc < existing.EndTime && (id == null || existing.Id != id));
            if (isOverlapped)
            {
                ModelState.AddModelError(string.Empty, "その時間帯は、すでに予約されています");
                return false;
            }

            return ModelState.IsValid;
        }

        // GET: /Reservations/Index
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var reservations = await _context.Reservations
                .Include(r => r.Room)
                .Include(r => r.User)
                .OrderBy(r => r.StartTime)
                .ToListAsync();
            
            ViewBag.UserId = userId;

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
            if (userId is null)
            {
                return Challenge();
            }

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

            DateTimeOffset startUtc = TimeHelper.ToUtcFromJst(start);
            DateTimeOffset endUtc = TimeHelper.ToUtcFromJst(end);

            if (TimeHelper.IsPastTime(startUtc))
            {
                ModelState.AddModelError("StartTime", "開始時刻は現在時刻以降を指定してください");
            }

            if (!ModelState.IsValid)
            {
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            // 部屋、予約人数、重複のチェック
            if (!await ValidateReservationAsync(null, model.RoomId, model.ParticipantCount, start, end))
            {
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

        // GET: /Reservations/Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == id);

            var userId = _userManager.GetUserId(User);

            if (reservation == null || userId is null || userId != reservation.UserId || reservation.IsCancelled || TimeHelper.IsPastTime(reservation.EndTime))
            {
                return NotFound();
            }

            DateTime startJst = TimeHelper.ToJstFromUtc(reservation.StartTime);
            DateTime endJst = TimeHelper.ToJstFromUtc(reservation.EndTime);

            var editReservation = new EditReservationViewModel
            {
                Id = reservation.Id,
                Title = reservation.Title,
                RoomId = reservation.RoomId,
                StartTime = startJst,
                EndTime = endJst,
                ParticipantCount = reservation.ParticipantCount,
                Announcement = reservation.Announcement,
                IsStarted = TimeHelper.IsPastTime(reservation.StartTime),
            };

            editReservation.Rooms = await LoadRoomsAsync();
            return View(editReservation);
        }

        // POST: /Reservations/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EditReservationViewModel model)
        {
            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (model.Id != id || userId is null || userId != reservation.UserId || reservation.IsCancelled || TimeHelper.IsPastTime(reservation.EndTime))
            {
                return NotFound();
            }

            bool isStarted = TimeHelper.IsPastTime(reservation.StartTime);
            model.IsStarted = isStarted;

            if (!ModelState.IsValid)
            {
                model.Title = reservation.Title;
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            DateTime start;

            // DBの開始時刻が現時刻より過去
            if (isStarted)
            {
                start = TimeHelper.ToJstFromUtc(reservation.StartTime);
            }
            // DBの開始時刻が現時刻より未来
            else
            {
                if (model.StartTime is not DateTime formStart)
                {
                    model.Title = reservation.Title;
                    model.Rooms = await LoadRoomsAsync();
                    return View(model);
                }

                start = formStart;
            }

            if (model.EndTime is not DateTime end)
            {
                model.Title = reservation.Title;
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            DateTimeOffset startUtc = TimeHelper.ToUtcFromJst(start);
            DateTimeOffset endUtc = TimeHelper.ToUtcFromJst(end);

            if (start >= end)
            {
                ModelState.AddModelError("EndTime", "終了時刻は開始時刻より後にしてください");
            }

            if (!isStarted && TimeHelper.IsPastTime(startUtc))
            {
                ModelState.AddModelError("StartTime", "開始時刻は現在時刻以降を指定してください");
            }

            if (!ModelState.IsValid)
            {
                model.Title = reservation.Title;
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            if (!await ValidateReservationAsync(id, model.RoomId, model.ParticipantCount, start, end))
            {
                model.Title = reservation.Title;
                model.Rooms = await LoadRoomsAsync();
                return View(model);
            }

            reservation.RoomId = model.RoomId;
            reservation.StartTime = startUtc;
            reservation.EndTime = endUtc;
            reservation.ParticipantCount = model.ParticipantCount;
            reservation.Announcement = model.Announcement;

            await _context.SaveChangesAsync();

            return RedirectToAction("Index");
        }

        // POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == id);

            var userId = _userManager.GetUserId(User);

            if (reservation == null || userId is null || userId != reservation.UserId || reservation.IsCancelled || (TimeHelper.IsPastTime(reservation.EndTime)))
            {
                return NotFound();
            }

            reservation.IsCancelled = true;

            await _context.SaveChangesAsync();

            return RedirectToAction("Index");
        }
    }
}
