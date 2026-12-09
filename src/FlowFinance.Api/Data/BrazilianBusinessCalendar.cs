namespace FlowFinance.Api.Data;

public static class BrazilianBusinessCalendar
{
    public static DateOnly FifthBusinessDay(int year, int month) =>
        NthBusinessDay(year, month, 5);

    public static DateOnly NthBusinessDay(int year, int month, int businessDayNumber)
    {
        if (businessDayNumber is < 1 or > 23)
            throw new ArgumentOutOfRangeException(nameof(businessDayNumber));

        var date = new DateOnly(year, month, 1);
        var businessDays = 0;
        while (date.Month == month)
        {
            if (IsBusinessDay(date))
                businessDays++;
            if (businessDays == businessDayNumber)
                return date;
            date = date.AddDays(1);
        }

        throw new ArgumentOutOfRangeException(
            nameof(businessDayNumber),
            "The requested business day does not occur in this month.");
    }

    private static bool IsBusinessDay(DateOnly date)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            return false;

        var easter = EasterSunday(date.Year);
        var fixedHolidays = new[]
        {
            new DateOnly(date.Year, 1, 1),
            new DateOnly(date.Year, 4, 21),
            new DateOnly(date.Year, 5, 1),
            new DateOnly(date.Year, 9, 7),
            new DateOnly(date.Year, 10, 12),
            new DateOnly(date.Year, 11, 2),
            new DateOnly(date.Year, 11, 15),
            new DateOnly(date.Year, 11, 20),
            new DateOnly(date.Year, 12, 25)
        };

        return !fixedHolidays.Contains(date) &&
            date != easter.AddDays(-48) &&
            date != easter.AddDays(-47) &&
            date != easter.AddDays(-2) &&
            date != easter.AddDays(60);
    }

    private static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }
}
