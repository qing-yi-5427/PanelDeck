package com.paneldeck.aida;

import java.time.Instant;
import java.time.LocalDateTime;
import java.time.ZoneId;

public final class PanelScheduleTest {
    private static final ZoneId HK = ZoneId.of("Asia/Hong_Kong");
    private static long time(String value) { return LocalDateTime.parse(value).atZone(HK).toInstant().toEpochMilli(); }
    private static void expect(long expected, long actual) {
        if (expected != actual) throw new AssertionError(expected + " != " + actual);
    }
    public static void main(String[] args) {
        PanelSchedule mixed = new PanelSchedule(22 * 60, 2 * 60, 10 * 60, 18 * 60, "", "");
        if (!mixed.isOn(time("2026-12-05T01:00"), HK)) throw new AssertionError("Friday continues into Saturday");
        expect(time("2026-12-05T02:00"), mixed.nextChange(time("2026-12-04T23:59"), 0, HK));
        expect(time("2026-12-05T10:00"), mixed.nextChange(time("2026-12-05T02:00"), 0, HK));
        expect(time("2026-12-05T08:13"), mixed.nextChange(time("2026-12-05T02:00"), time("2026-12-05T08:13"), HK));
        expect(time("2026-12-05T18:00"), mixed.nextChange(time("2026-12-05T02:00"), time("2026-12-05T12:00"), HK));

        PanelSchedule contiguous = new PanelSchedule(22 * 60, 10 * 60, 10 * 60, 18 * 60, "", "");
        expect(time("2026-12-05T18:00"), contiguous.nextChange(time("2026-12-04T23:00"), 0, HK));
        PanelSchedule holidays = new PanelSchedule(22 * 60, 2 * 60, 10 * 60, 18 * 60, "2026/12/3;2026-12-5", "2026.12.5");
        expect(time("2026-12-03T02:00"), holidays.nextChange(time("2026-12-02T23:00"), 0, HK));
        expect(time("2026-12-05T22:00"), holidays.nextChange(time("2026-12-05T03:00"), 0, HK));
        PanelSchedule empty = new PanelSchedule(120, 120, 480, 480, "", "");
        expect(0, empty.nextChange(time("2026-12-05T16:00"), 0, HK));
        // Synthetic next-year holiday and make-up Saturday; do not depend on an online calendar.
        PanelSchedule newYear = new PanelSchedule(22*60,2*60,10*60,18*60,"2027-01-01","2027-01-02");
        expect(time("2027-01-01T02:00"), newYear.nextChange(time("2026-12-31T23:59"),0,HK));
        expect(time("2027-01-01T10:00"), newYear.nextChange(time("2027-01-01T02:01"),0,HK));
        expect(time("2027-01-02T22:00"), newYear.nextChange(time("2027-01-01T18:00"),0,HK));

        ZoneId ny = ZoneId.of("America/New_York");
        PanelSchedule spring = new PanelSchedule(150, 210, 150, 210, "", "");
        expect(Instant.parse("2026-03-08T07:00:00Z").toEpochMilli(),
                spring.nextChange(Instant.parse("2026-03-08T06:55:00Z").toEpochMilli(), 0, ny));
        PanelSchedule fall = new PanelSchedule(90, 180, 90, 180, "", "");
        long firstHour = Instant.parse("2026-11-01T05:55:00Z").toEpochMilli();
        long secondHour = Instant.parse("2026-11-01T06:00:00Z").toEpochMilli();
        expect(secondHour, fall.nextChange(firstHour, 0, ny));
        expect(Instant.parse("2026-11-01T06:30:00Z").toEpochMilli(), fall.nextChange(secondHour, 0, ny));
        System.out.println("PASS: overnight schedules, New Year boundaries, contiguous windows, calendar overrides, temporary wake, DST gap and fold");
    }
}
