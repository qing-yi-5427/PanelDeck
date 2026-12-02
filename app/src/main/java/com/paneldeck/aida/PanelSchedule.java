package com.paneldeck.aida;

import java.time.DayOfWeek;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;
import java.time.format.DateTimeParseException;
import java.time.zone.ZoneOffsetTransition;
import java.time.zone.ZoneRules;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;
import java.util.TreeSet;

/** Local wall-clock windows, with holiday and make-up workday overrides. */
final class PanelSchedule {
    private static final DateTimeFormatter DATE = DateTimeFormatter.ofPattern("yyyy-M-d", Locale.CHINA);
    final int workStart, workEnd, restStart, restEnd;
    final String holidayText, workdayText;
    private final Set<LocalDate> holidays, workdays;

    PanelSchedule(int workStart, int workEnd, int restStart, int restEnd, String holidayText, String workdayText) {
        this.workStart = workStart;
        this.workEnd = workEnd;
        this.restStart = restStart;
        this.restEnd = restEnd;
        this.holidayText = holidayText;
        this.workdayText = workdayText;
        holidays = parseDates(holidayText);
        workdays = parseDates(workdayText);
    }

    private static Set<LocalDate> parseDates(String text) {
        Set<LocalDate> dates = new HashSet<>();
        for (String value : text.split("[,，;；\\s]+")) {
            if (value.isEmpty()) continue;
            try { dates.add(LocalDate.parse(value.replace('/', '-').replace('.', '-'), DATE)); }
            catch (DateTimeParseException ignored) { }
        }
        return dates;
    }

    private boolean restDay(LocalDate date) {
        if (workdays.contains(date)) return false;
        DayOfWeek day = date.getDayOfWeek();
        return holidays.contains(date) || day == DayOfWeek.SATURDAY || day == DayOfWeek.SUNDAY;
    }

    boolean isOn(long time, ZoneId zone) {
        ZonedDateTime now = Instant.ofEpochMilli(time).atZone(zone);
        int minute = now.getHour() * 60 + now.getMinute();
        boolean rest = restDay(now.toLocalDate());
        int start = rest ? restStart : workStart, end = rest ? restEnd : workEnd;
        if (minute >= start && (start > end || minute < end)) return true;
        boolean yesterdayRest = restDay(now.toLocalDate().minusDays(1));
        int previousStart = yesterdayRest ? restStart : workStart, previousEnd = yesterdayRest ? restEnd : workEnd;
        return previousStart > previousEnd && minute < previousEnd;
    }

    long nextChange(long from, long holdUntil, ZoneId zone) {
        if (holdUntil > from) {
            if (!isOn(holdUntil, zone)) return holdUntil;
            from = holdUntil;
        }
        if (workStart == workEnd && restStart == restEnd) return 0;
        boolean on = isOn(from, zone);
        ZoneRules rules = zone.getRules();
        // With finite date overrides a non-empty weekly schedule eventually changes.
        // Midnight also covers days whose schedule type differs from yesterday's.
        for (LocalDate date = Instant.ofEpochMilli(from).atZone(zone).toLocalDate(); ; date = date.plusDays(1)) {
            TreeSet<Long> candidates = new TreeSet<>();
            Instant midnight = date.atStartOfDay(zone).toInstant();
            candidates.add(midnight.toEpochMilli());
            boolean rest = restDay(date);
            int start = rest ? restStart : workStart, end = rest ? restEnd : workEnd;
            if (start != end) {
                addBoundary(candidates, rules, date, start);
                if (start < end) addBoundary(candidates, rules, date, end);
            }
            boolean yesterdayRest = restDay(date.minusDays(1));
            int previousStart = yesterdayRest ? restStart : workStart, previousEnd = yesterdayRest ? restEnd : workEnd;
            if (previousStart > previousEnd) addBoundary(candidates, rules, date, previousEnd);
            // A gap can jump over a configured minute. A fold can re-enter an interval.
            ZoneOffsetTransition shift = rules.nextTransition(midnight.minusNanos(1));
            if (shift != null && shift.getInstant().isBefore(date.plusDays(1).atStartOfDay(zone).toInstant()))
                candidates.add(shift.getInstant().toEpochMilli());
            for (long candidate : candidates) {
                if (candidate > from && isOn(candidate, zone) != on) return candidate;
            }
        }
    }

    private static void addBoundary(Set<Long> candidates, ZoneRules rules, LocalDate day, int minute) {
        LocalDateTime local = day.atStartOfDay().plusMinutes(minute);
        for (ZoneOffset offset : rules.getValidOffsets(local)) candidates.add(local.toInstant(offset).toEpochMilli());
    }
}
