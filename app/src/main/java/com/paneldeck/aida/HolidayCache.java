package com.paneldeck.aida;

import java.util.Collection;
import java.util.Collections;
import java.util.TreeSet;

/** Each year's holidays and transfer workdays are replaced as one transaction. */
final class HolidayCache {
    private final TreeSet<String> holidays = new TreeSet<>(), workdays = new TreeSet<>();

    HolidayCache(String holidays, String workdays) {
        for (String date : holidays.split(",")) if (!date.isEmpty()) this.holidays.add(date);
        for (String date : workdays.split(",")) if (!date.isEmpty()) this.workdays.add(date);
    }

    static boolean due(long now, long success, long failure) {
        if (failure > 0 && failure >= success && failure <= now) return now - failure >= 6 * 3600000L;
        return success <= 0 || success > now || now - success >= 7 * 24 * 3600000L;
    }

    static void validate(int year, Collection<String> days, Collection<String> shifts) {
        if (new TreeSet<>(days).size() < 7 || !Collections.disjoint(days, shifts))
            throw new IllegalArgumentException("Incomplete or conflicting calendar");
        for (String day : days) checkYear(year, day);
        for (String day : shifts) checkYear(year, day);
    }
    private static void checkYear(int year, String day) {
        if (java.time.LocalDate.parse(day).getYear() != year) throw new IllegalArgumentException("Wrong year");
    }

    void replace(int year, Collection<String> days, Collection<String> shifts) {
        validate(year, days, shifts);
        holidays.removeIf(d -> d.startsWith(year + "-"));
        workdays.removeIf(d -> d.startsWith(year + "-"));
        holidays.addAll(days);
        workdays.addAll(shifts);
    }

    String years() {
        TreeSet<String> years = new TreeSet<>();
        for (String day : holidays) if (day.length() == 10) years.add(day.substring(0, 4));
        return String.join(",", years);
    }
    String holidays() { return String.join(",", holidays); }
    String workdays() { return String.join(",", workdays); }
}
