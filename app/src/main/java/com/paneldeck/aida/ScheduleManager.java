package com.paneldeck.aida;

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;

import java.time.Instant;
import java.time.ZoneId;
import java.time.ZonedDateTime;
import java.util.Locale;

final class ScheduleManager {
    static final String PREFS = "panel_deck_preferences";
    static final String KEY_ENABLED = "schedule_enabled";
    static final String KEY_HOME_URL = "home_url";
    static final String KEY_WORK_START = "work_start";
    static final String KEY_WORK_END = "work_end";
    static final String KEY_REST_START = "rest_start";
    static final String KEY_REST_END = "rest_end";
    static final String KEY_HOLIDAYS = "holiday_dates";
    static final String KEY_WORKDAYS = "special_workdays";
    static final String KEY_OVERRIDE_UNTIL = "override_until";
    static final String KEY_SCHEDULE_MODE = "schedule_mode";
    static final String DEFAULT_HOME = "http://192.168.1.100:8080/";

    private static final int REQUEST_ALARM = 7001;
    private static final int REQUEST_WAKE = 7002;
    private static PanelSchedule cached;

    private ScheduleManager() {}

    static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    static void ensureDefaults(Context context) {
        SharedPreferences p = prefs(context);
        SharedPreferences.Editor edit = p.edit();
        // Remove retired display controls while retaining pairing and schedule preferences.
        edit.remove("screen_brightness").remove("desktop_mode").remove("fullscreen_mode");
        if (!p.contains(KEY_ENABLED)) {
            edit.putBoolean(KEY_ENABLED, true)
                    .putString(KEY_HOME_URL, DEFAULT_HOME)
                    .putInt(KEY_WORK_START, 2 * 60)
                    .putInt(KEY_WORK_END, 20 * 60 + 30)
                    .putInt(KEY_REST_START, 2 * 60)
                    .putInt(KEY_REST_END, 8 * 60);
        }
        // Version 2 changes the configured intervals from "screen off" to "screen on".
        if (p.getInt(KEY_SCHEDULE_MODE, 1) < 2) {
            edit.putInt(KEY_SCHEDULE_MODE, 2)
                    .putLong(KEY_OVERRIDE_UNTIL, System.currentTimeMillis() + 10 * 60_000L);
        }
        edit.apply();
    }

    static boolean isOff(Context context, long atMillis) {
        if (DesktopLinkService.enabled(context)) return "off".equals(DesktopLinkService.screenMode());
        SharedPreferences p = prefs(context);
        if (!p.getBoolean(KEY_ENABLED, true)) return false;
        if (p.getLong(KEY_OVERRIDE_UNTIL, 0L) > atMillis) return false;
        return !schedule(p).isOn(atMillis, ZoneId.systemDefault());
    }

    private static int minute(SharedPreferences p, String key, int fallback) {
        int value = p.getInt(key, fallback);
        return value >= 0 && value < 24 * 60 ? value : fallback;
    }

    private static synchronized PanelSchedule schedule(SharedPreferences p) {
        int workStart = minute(p, KEY_WORK_START, 120), workEnd = minute(p, KEY_WORK_END, 1230);
        int restStart = minute(p, KEY_REST_START, 120), restEnd = minute(p, KEY_REST_END, 480);
        String holidays = p.getString(KEY_HOLIDAYS, ""), workdays = p.getString(KEY_WORKDAYS, "");
        if (cached == null || cached.workStart != workStart || cached.workEnd != workEnd
                || cached.restStart != restStart || cached.restEnd != restEnd
                || !cached.holidayText.equals(holidays) || !cached.workdayText.equals(workdays)) {
            cached = new PanelSchedule(workStart, workEnd, restStart, restEnd, holidays, workdays);
        }
        return cached;
    }

    static long nextChange(Context context, long fromMillis) {
        SharedPreferences p = prefs(context);
        if (DesktopLinkService.enabled(context) || !p.getBoolean(KEY_ENABLED, true)) return 0L;
        return schedule(p).nextChange(fromMillis, p.getLong(KEY_OVERRIDE_UNTIL, 0L), ZoneId.systemDefault());
    }

    static synchronized void scheduleNext(Context context) {
        ensureDefaults(context);
        AlarmManager alarms = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        Intent intent = new Intent(context, ScheduleReceiver.class).setAction(ScheduleReceiver.ACTION_TICK);
        PendingIntent pending = PendingIntent.getBroadcast(context, REQUEST_ALARM, intent,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
        alarms.cancel(pending);
        Intent wakeIntent = new Intent(context, MainActivity.class)
                .setAction(MainActivity.ACTION_WAKE)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_REORDER_TO_FRONT);
        PendingIntent wakePending = PendingIntent.getActivity(context, REQUEST_WAKE, wakeIntent,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
        alarms.cancel(wakePending);
        if (DesktopLinkService.enabled(context)) return;
        long next = nextChange(context, System.currentTimeMillis());
        if (next == 0L) return;
        if (canScheduleExactly(context)) {
            try {
                if (isOff(context, next)) {
                    alarms.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, next, pending);
                } else {
                    alarms.setAlarmClock(new AlarmManager.AlarmClockInfo(next, wakePending), wakePending);
                }
                return;
            } catch (SecurityException permissionChanged) {
                // The user can revoke permission between the check and the system call.
            }
        }
        // Inexact alarms can arrive late. The receiver applies the schedule at delivery time.
        alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, next, pending);
    }

    static boolean canScheduleExactly(Context context) {
        AlarmManager alarms = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        return Build.VERSION.SDK_INT < Build.VERSION_CODES.S || alarms.canScheduleExactAlarms();
    }

    static String formatTime(int minute) {
        return String.format(Locale.CHINA, "%02d:%02d", minute / 60, minute % 60);
    }

    static String formatNext(Context context, long millis) {
        ZonedDateTime z = Instant.ofEpochMilli(millis).atZone(ZoneId.systemDefault());
        ZonedDateTime now = ZonedDateTime.now();
        if (z.toLocalDate().equals(now.toLocalDate())) {
            return String.format(Locale.CHINA, "今天 %02d:%02d", z.getHour(), z.getMinute());
        }
        if (z.toLocalDate().equals(now.toLocalDate().plusDays(1))) {
            return String.format(Locale.CHINA, "明天 %02d:%02d", z.getHour(), z.getMinute());
        }
        return String.format(Locale.CHINA, "%d月%d日 %02d:%02d", z.getMonthValue(), z.getDayOfMonth(), z.getHour(), z.getMinute());
    }

}
