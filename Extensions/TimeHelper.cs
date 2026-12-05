namespace MeetingReservationSystem.Extensions
{
    public static class TimeHelper
    {
        public static readonly TimeSpan JstOffset = TimeSpan.FromHours(9);

        // jst→utc
        public static DateTimeOffset ToUtcFromJst(DateTime jstDateTime)
        {
            var unspecified = DateTime.SpecifyKind(jstDateTime, DateTimeKind.Unspecified);
            var jst = new DateTimeOffset(unspecified, JstOffset);
            return jst.ToUniversalTime();
        }

        // utc→jst
        public static DateTimeOffset ToJstFromUtc(DateTimeOffset utcDateTimeOffset)
        {
            return utcDateTimeOffset.ToOffset(JstOffset).DateTime;
        }

        // 指定した時刻が過去かの判定(現在の分は含まない)
        public static bool IsPastTime(DateTimeOffset targetTime)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            DateTimeOffset nowMinute = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);

            return targetTime < nowMinute;
        }
    }
}
