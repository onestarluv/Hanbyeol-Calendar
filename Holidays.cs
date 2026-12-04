using System.Globalization;

namespace DeskCalendar;

/// <summary>
/// 대한민국 공휴일 계산.
/// - 양력 고정 공휴일 + 음력 공휴일(설날·부처님오신날·추석, .NET 내장 KoreanLunisolarCalendar 사용)
/// - 대체공휴일 규칙(공휴일에 관한 법률 기준)
/// - 선거일·임시공휴일은 미리 계산할 수 없어서 아래 표에 직접 적어 둔다(새로 지정되면 여기에 추가)
/// </summary>
public static class KoreanHolidays
{
    private static readonly KoreanLunisolarCalendar Lunar = new();
    private static readonly Dictionary<int, Dictionary<DateTime, string>> Cache = new();

    /// <summary>선거일·임시공휴일 (계산 불가라 직접 관리)</summary>
    private static readonly (DateTime Date, string Name)[] Special =
    [
        (new(2022, 3, 9), "대통령선거"),
        (new(2022, 6, 1), "지방선거"),
        (new(2023, 10, 2), "임시공휴일"),
        (new(2024, 4, 10), "국회의원선거"),
        (new(2024, 10, 1), "국군의날"),
        (new(2025, 1, 27), "임시공휴일"),
        (new(2025, 6, 3), "대통령선거"),
        (new(2026, 6, 3), "지방선거"),
        (new(2028, 4, 12), "국회의원선거"),
    ];

    public static string? Get(DateTime date) =>
        ForYear(date.Year).TryGetValue(date.Date, out var name) ? name : null;

    public static IReadOnlyDictionary<DateTime, string> ForYear(int year)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(year, out var map))
                Cache[year] = map = Build(year);
            return map;
        }
    }

    private static Dictionary<DateTime, string> Build(int y)
    {
        var days = new Dictionary<DateTime, List<string>>();
        void Add(DateTime d, string name)
        {
            if (d.Year != y) return;
            if (!days.TryGetValue(d, out var list)) days[d] = list = [];
            list.Add(name);
        }

        // ── 양력 고정 ──
        Add(new(y, 1, 1), "신정");
        Add(new(y, 3, 1), "삼일절");
        if (y >= 2026) Add(new(y, 5, 1), "노동절");
        if (y >= 1975) Add(new(y, 5, 5), "어린이날");
        Add(new(y, 6, 6), "현충일");
        if (y >= 2026 || y < 2008) Add(new(y, 7, 17), "제헌절");
        Add(new(y, 8, 15), "광복절");
        Add(new(y, 10, 3), "개천절");
        if (y >= 2013 || y < 1991) Add(new(y, 10, 9), "한글날");
        Add(new(y, 12, 25), "성탄절");

        // ── 음력 ──
        var seollal = LunarToSolar(y, 1, 1);
        var buddha = LunarToSolar(y, 4, 8);
        var chuseok = LunarToSolar(y, 8, 15);
        if (seollal is { } s)
        {
            Add(s.AddDays(-1), "설날 연휴");
            Add(s, "설날");
            Add(s.AddDays(1), "설날 연휴");
        }
        if (buddha is { } b) Add(b, "부처님오신날");
        if (chuseok is { } c)
        {
            Add(c.AddDays(-1), "추석 연휴");
            Add(c, "추석");
            Add(c.AddDays(1), "추석 연휴");
        }

        foreach (var (date, name) in Special)
            Add(date, name);

        // ── 대체공휴일 ──
        bool Overlaps(DateTime d) => days.TryGetValue(d, out var l) && l.Count > 1;
        static bool IsWeekend(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        // 대체 사유가 생긴 날짜(같은 날 두 공휴일이 겹쳐도 대체일은 하나) → 대체일을 붙일 기준일
        var triggers = new SortedDictionary<DateTime, (DateTime After, string Name)>();
        void Trigger(DateTime day, DateTime after, string name) => triggers.TryAdd(day, (after, name));

        if (y >= 2014)
        {
            // 설날·추석 연휴: 일요일이거나 다른 공휴일과 겹치면 (토요일은 해당 없음)
            foreach (var (center, name) in new[] { (seollal, "설날"), (chuseok, "추석") })
            {
                if (center is not { } ctr) continue;
                for (int i = -1; i <= 1; i++)
                {
                    var d = ctr.AddDays(i);
                    if (d.DayOfWeek == DayOfWeek.Sunday || Overlaps(d))
                        Trigger(d, ctr.AddDays(1), $"{name} 대체공휴일");
                }
            }

            var children = new DateTime(y, 5, 5);
            if (IsWeekend(children) || Overlaps(children))
                Trigger(children, children, "어린이날 대체공휴일");
        }

        if (y >= 2022) // 국경일 대체공휴일(2021.8 시행)
        {
            foreach (var (m, d, name) in new[] { (3, 1, "삼일절"), (8, 15, "광복절"), (10, 3, "개천절"), (10, 9, "한글날") })
            {
                var date = new DateTime(y, m, d);
                if (IsWeekend(date)) Trigger(date, date, $"{name} 대체공휴일");
            }
        }
        else if (y == 2021)
        {
            foreach (var (m, d, name) in new[] { (8, 15, "광복절"), (10, 3, "개천절"), (10, 9, "한글날") })
            {
                var date = new DateTime(y, m, d);
                if (IsWeekend(date)) Trigger(date, date, $"{name} 대체공휴일");
            }
        }

        if (y >= 2023)
        {
            if (buddha is { } bd && IsWeekend(bd)) Trigger(bd, bd, "부처님오신날 대체공휴일");
            var xmas = new DateTime(y, 12, 25);
            if (IsWeekend(xmas)) Trigger(xmas, xmas, "성탄절 대체공휴일");
        }

        if (y >= 2026)
        {
            var constitution = new DateTime(y, 7, 17);
            if (IsWeekend(constitution)) Trigger(constitution, constitution, "제헌절 대체공휴일");
        }

        // 기준일 다음부터 '주말도 공휴일도 아닌 첫날'을 대체공휴일로
        foreach (var (_, (after, name)) in triggers)
        {
            var d = after.AddDays(1);
            while (IsWeekend(d) || days.ContainsKey(d)) d = d.AddDays(1);
            Add(d, name);
        }

        return days.ToDictionary(kv => kv.Key, kv => string.Join(" · ", kv.Value.Distinct()));
    }

    /// <summary>음력 날짜(윤달 아님) → 양력. 계산 범위(918~2050년)를 벗어나면 null.</summary>
    private static DateTime? LunarToSolar(int year, int month, int day)
    {
        try
        {
            int leap = Lunar.GetLeapMonth(year); // 0이면 윤달 없음. L이면 L번째 달이 윤달
            int m = leap > 0 && month >= leap ? month + 1 : month;
            return Lunar.ToDateTime(year, m, day, 0, 0, 0, 0);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}

/// <summary>사용자가 지정한 휴일 / 끈 공휴일 / 휴무. holidays.json에 저장.</summary>
public sealed class HolidayStore
{
    private const string FileName = "holidays.json";

    public sealed class Data
    {
        public Dictionary<string, string> Custom { get; set; } = new();
        public HashSet<string> Disabled { get; set; } = new();
        /// <summary>휴무(쉬는 날). 공휴일·휴일과 별개로, 칸 배경이 회색이 된다.</summary>
        public HashSet<string> DaysOff { get; set; } = new();
    }

    public bool IsDayOff(DateTime d) => _data.DaysOff.Contains(Key(d));

    public void SetDayOff(DateTime d, bool off)
    {
        if (off) _data.DaysOff.Add(Key(d));
        else _data.DaysOff.Remove(Key(d));
        Save();
    }

    private readonly Data _data = Storage.Load<Data>(FileName) ?? new Data();

    // Windows 지역 형식과 상관없이 항상 서기 날짜로 저장한다
    private static string Key(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string? Official(DateTime d) => KoreanHolidays.Get(d);
    public bool IsDisabled(DateTime d) => _data.Disabled.Contains(Key(d));
    public string? Custom(DateTime d) => _data.Custom.TryGetValue(Key(d), out var n) ? n : null;

    /// <summary>화면에 표시할 휴일 이름. 휴일이 아니면 null.</summary>
    public string? NameFor(DateTime d, bool showOfficial)
    {
        if (Custom(d) is { } custom) return custom;
        if (showOfficial && !IsDisabled(d)) return Official(d);
        return null;
    }

    public void SetCustom(DateTime d, string name)
    {
        _data.Custom[Key(d)] = string.IsNullOrWhiteSpace(name) ? "휴일" : name.Trim();
        Save();
    }

    public void RemoveCustom(DateTime d)
    {
        _data.Custom.Remove(Key(d));
        Save();
    }

    public void SetDisabled(DateTime d, bool disabled)
    {
        if (disabled) _data.Disabled.Add(Key(d));
        else _data.Disabled.Remove(Key(d));
        Save();
    }

    private void Save() => Storage.Save(FileName, _data);
}
