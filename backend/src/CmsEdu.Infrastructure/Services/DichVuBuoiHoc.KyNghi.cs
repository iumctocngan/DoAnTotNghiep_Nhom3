using System.Data;
using CmsEdu.Application.Common.Exceptions;
using CmsEdu.Application.Sessions;
using CmsEdu.Domain.Entities;
using CmsEdu.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmsEdu.Infrastructure.Services;

public partial class DichVuBuoiHoc
{
    public Task<List<PhanHoiKyNghi>> LayKyNghiAsync(DateOnly tuNgay, DateOnly denNgay, CancellationToken maHuy)
    {
        KiemTraKhoangNgay(tuNgay, denNgay);
        return nguCanh.CenterClosures.AsNoTracking()
            .Where(x => x.StartDate <= denNgay && x.ResumeDate > tuNgay)
            .OrderBy(x => x.StartDate).Select(x => new PhanHoiKyNghi(x.StartDate, x.ResumeDate))
            .ToListAsync(maHuy);
    }

    public async Task<PhanHoiKyNghi> TaoKyNghiAsync(YeuCauNghiToanTrungTam yeuCau, CancellationToken maHuy)
    {
        if (nguoiDungHienTai.Role != UserRole.Admin)
            throw new ForbiddenAccessException("Bạn không có quyền lên lịch nghỉ toàn trung tâm.");
        var start = yeuCau.StartDate;
        if (start < DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)) ||
            start > DateOnly.MaxValue.AddDays(-31))
            throw new ValidationException("Ngày bắt đầu kỳ nghỉ không hợp lệ.");
        var resume = yeuCau.Duration switch
        {
            "oneWeek" => start.AddDays(7),
            "twoWeeks" => start.AddDays(14),
            "oneMonth" => start.AddMonths(1),
            _ => throw new ValidationException("Chọn nghỉ 1 tuần, 2 tuần hoặc 1 tháng.")
        };

        await using var transaction = await nguCanh.Database.BeginTransactionAsync(IsolationLevel.Serializable, maHuy);
        var holidays = await nguCanh.CenterClosures.Where(x => x.ResumeDate > start).ToListAsync(maHuy);
        if (holidays.Any(x => x.StartDate == start && x.ResumeDate == resume))
            return new(start, resume);
        if (holidays.Any(x => x.StartDate < resume))
            throw new ConflictException("Khoảng ngày đã trùng với một kỳ nghỉ toàn trung tâm.");

        var sessions = await nguCanh.Sessions.Include(x => x.Class)
            .Where(x => x.SessionDate >= start).ToListAsync(maHuy);
        var classes = await nguCanh.Classes
            .Where(x => x.Status == ClassStatus.Active && x.StartDate < resume &&
                (x.EndDate == null || x.EndDate >= start)).ToListAsync(maHuy);
        var closedDates = Enumerable.Range(start.DayNumber, resume.DayNumber - start.DayNumber)
            .Select(DateOnly.FromDayNumber).ToLookup(date => date.DayOfWeek);
        var shifts = classes.ToDictionary(x => x.Id, x =>
        {
            var closedSlots = closedDates[x.DayOfWeek].Where(date => date >= x.StartDate).ToList();
            return closedSlots.Count > 0 && closedSlots[0] <= (x.EndDate ?? resume) ? closedSlots.Count : 0;
        });
        var affectedByExistingBookings = sessions.Where(x => x.SessionDate < resume && x.Status != SessionStatus.Cancelled)
            .Select(x => x.ClassId).ToHashSet();

        DateOnly Move(DateOnly date, int weeks)
        {
            for (var i = 0; i < weeks; i++)
            {
                do
                {
                    if (date > DateOnly.MaxValue.AddDays(-7))
                        throw new ConflictException("Không thể dời lịch vì đã vượt giới hạn ngày.");
                    date = date.AddDays(7);
                } while (holidays.Any(x => x.StartDate <= date && date < x.ResumeDate));
            }
            return date;
        }

        var moves = new Dictionary<int, DateOnly>();
        foreach (var session in sessions.Where(x => x.Status != SessionStatus.Cancelled || x.IsRegular == true))
        {
            var date = session.SessionDate;
            var weeks = shifts.GetValueOrDefault(session.ClassId);
            if (weeks == 0 && !affectedByExistingBookings.Contains(session.ClassId)) continue;
            if (date.DayOfWeek != session.Class.DayOfWeek || weeks == 0)
                weeks = Math.Max(weeks, closedDates[date.DayOfWeek].Count(x => x >= session.Class.StartDate));
            var target = Move(date, weeks);
            while (target < resume) target = Move(target, 1);
            if (target != date) moves.Add(session.Id, target);
        }

        var moving = sessions.Where(x => moves.ContainsKey(x.Id)).ToList();
        var ids = moves.Keys.ToArray();
        if (moving.Any(x => x.Status == SessionStatus.Completed) ||
            await nguCanh.Attendances.AnyAsync(x => ids.Contains(x.SessionId), maHuy) ||
            await nguCanh.StudentRemarks.AnyAsync(x => x.SessionId.HasValue && ids.Contains(x.SessionId.Value), maHuy) ||
            await nguCanh.Set<Assessment>().AnyAsync(x => x.SessionId.HasValue && ids.Contains(x.SessionId.Value), maHuy))
            throw new ConflictException("Có buổi cần dời đã hoàn tất hoặc có dữ liệu điểm danh, nhận xét hay đánh giá. Hãy kiểm tra lại ngày nghỉ.");

        DateOnly TargetDate(Session session) => moves.GetValueOrDefault(session.Id, session.SessionDate);
        var teacherSlots = sessions.Where(x => x.Status != SessionStatus.Cancelled)
            .ToLookup(x => (x.Class.MainTeacherUserId, TargetDate(x)));
        var regularSlots = sessions.Where(x => x.IsRegular == true)
            .ToLookup(x => (x.ClassId, TargetDate(x)));
        foreach (var session in moving)
        {
            var target = moves[session.Id];
            if ((session.IsRegular == true && regularSlots[(session.ClassId, target)].Count() > 1) ||
                (session.Status != SessionStatus.Cancelled && teacherSlots[(session.Class.MainTeacherUserId, target)].Any(x =>
                    x.Id != session.Id && x.StartTime < session.EndTime && session.StartTime < x.EndTime)))
                throw new ConflictException($"Lịch dời bị trùng buổi học ngày {target:dd/MM/yyyy} của lớp {session.Class.Name}.");
        }

        var affectedClasses = moving.Select(x => x.ClassId).ToHashSet();
        var lessonSchedules = sessions.Where(x => affectedClasses.Contains(x.ClassId) &&
            x.LessonId.HasValue && x.Status != SessionStatus.Cancelled).GroupBy(x => x.ClassId);
        foreach (var lessons in lessonSchedules)
        {
            var before = lessons.OrderBy(x => x.SessionDate).ThenBy(x => x.StartTime).ThenBy(x => x.Id);
            var after = lessons.OrderBy(TargetDate).ThenBy(x => x.StartTime).ThenBy(x => x.Id);
            if (!before.SequenceEqual(after))
                throw new ConflictException($"Lịch dời làm đổi thứ tự bài học của lớp {lessons.First().Class.Name}. Hãy kiểm tra các buổi học bù.");
        }

        foreach (var lop in classes.Where(x => x.EndDate.HasValue && shifts[x.Id] > 0))
        {
            var end = lop.EndDate!.Value;
            var daysSinceLastSlot = ((int)end.DayOfWeek - (int)lop.DayOfWeek + 7) % 7;
            var movedEnd = Move(end.AddDays(-daysSinceLastSlot), shifts[lop.Id]);
            lop.EndDate = movedEnd.AddDays(Math.Min(daysSinceLastSlot, DateOnly.MaxValue.DayNumber - movedEnd.DayNumber));
        }
        foreach (var session in moving)
        {
            if (session.Class.EndDate is DateOnly end && TargetDate(session) > end)
                session.Class.EndDate = TargetDate(session);
        }

        // Release the filtered unique keys before changing dates to slots held by other moving sessions.
        var regular = moving.Where(x => x.IsRegular == true).ToList();
        foreach (var session in regular) session.IsRegular = false;
        await nguCanh.SaveChangesAsync(maHuy);
        foreach (var session in moving) session.SessionDate = moves[session.Id];
        foreach (var session in regular) session.IsRegular = true;
        nguCanh.CenterClosures.Add(new CenterClosure { StartDate = start, ResumeDate = resume });
        await nguCanh.SaveChangesAsync(maHuy);
        await transaction.CommitAsync(maHuy);
        return new(start, resume);
    }

    private async Task KiemTraNgayNghiAsync(DateOnly date, CancellationToken maHuy)
    {
        if (await nguCanh.CenterClosures.AnyAsync(x => x.StartDate <= date && x.ResumeDate > date, maHuy))
            throw new ConflictException("Trung tâm nghỉ vào ngày đã chọn.");
    }
}
