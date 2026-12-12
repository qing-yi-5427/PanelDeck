package com.paneldeck.aida;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

public final class HolidayCacheTest {
    private static void check(boolean condition) {
        if (!condition) throw new AssertionError("Calendar cache");
    }
    public static void main(String[] args) {
        HolidayCache cache = new HolidayCache("2026-05-02,2027-02-01","2026-08-01,2027-05-06");
        List<String> dates = new ArrayList<>();
        for (int i=1; i<=7; i++) dates.add("2026-01-0"+i);
        cache.replace(2026, dates, Collections.emptyList());
        check(cache.years().equals("2026,2027") && cache.workdays().equals("2027-05-06"));
        check(cache.holidays().endsWith(",2027-02-01") && !cache.holidays().contains("2026-05-02"));
        String saved = cache.holidays();
        try { cache.replace(2026, dates, dates); throw new AssertionError(); }
        catch (IllegalArgumentException expected) { check(saved.equals(cache.holidays())); }
        try { cache.replace(2027, dates, Collections.emptyList()); throw new AssertionError(); }
        catch (IllegalArgumentException expected) { check(saved.equals(cache.holidays())); }
        try { cache.replace(2027, Collections.nCopies(9,"2027-01-02"), dates); throw new AssertionError(); }
        catch (IllegalArgumentException expected) { check(saved.equals(cache.holidays())); }
        long h=3600000L;
        check(!HolidayCache.due(2*h,h,0) && HolidayCache.due(169*h,h,0));
        check(!HolidayCache.due(6*h,h,2*h) && HolidayCache.due(8*h,h,2*h));
        check(HolidayCache.due(h,3*h,0) && HolidayCache.due(2*h,0,0));
        System.out.println("PASS holiday merge, failure retention, conflicts, cross-year, retry and clock changes");
    }
}
