package com.paneldeck.aida;
public final class DesktopPolicyTest {
    private static void check(String expected, String actual) { if (!expected.equals(actual)) throw new AssertionError(expected + " != " + actual); }
    public static void main(String[] args) throws Exception {
        String[] pairing = LanAddress.pairingFields("paneldeck:pair:http://192.168.1.10:19864|10230010");
        check("http://192.168.1.10:19864", pairing[0]); check("10230010", pairing[1]);
        for (String invalid : new String[]{"https://example.org", "paneldeck:pair:http://8.8.8.8:8080|12345678",
                "paneldeck:pair:http://192.168.1.10:8080|123456789", "paneldeck:pair:http://192.168.1.10:8080"}) {
            try { LanAddress.pairingFields(invalid); throw new AssertionError("Invalid pairing QR accepted"); }
            catch (IllegalArgumentException expected) { }
        }
        if (!DesktopScreenPolicy.needsWake(true, "on", false, true, false)) throw new AssertionError("Wake sleeping phone");
        if (!DesktopScreenPolicy.needsWake(true, "on", true, true, false)) throw new AssertionError("Open panel on already-lit lock screen");
        if (DesktopScreenPolicy.needsWake(true, "on", true, true, true)) throw new AssertionError("Do not repeatedly launch panel over keyguard");
        if (DesktopScreenPolicy.needsWake(true, "on", true, false, false)) throw new AssertionError("Do not interrupt another unlocked app");
        if (DesktopScreenPolicy.needsWake(false, "on", false, true, false)) throw new AssertionError("Offline must not wake");
        if (DesktopScreenPolicy.needsWake(true, "off", false, true, false)) throw new AssertionError("Sleeping PC must not wake phone");
        if (!DesktopScreenPolicy.wakeAttemptDue(false, 5000L, 0L)) throw new AssertionError("First wake must not wait for the retry interval");
        if (!DesktopScreenPolicy.wakeAttemptDue(true, 105000L, 100000L)) throw new AssertionError("A fresh display off-to-on transition must wake immediately");
        if (DesktopScreenPolicy.wakeAttemptDue(false, 106000L, 105000L)) throw new AssertionError("Repeated on packets must retain wake retry throttling");
        if (!DesktopScreenPolicy.wakeAttemptDue(false, 120000L, 105000L)) throw new AssertionError("Wake retries resume after 15 seconds");
        check("on", DesktopScreenPolicy.decide(false, false, false, false));
        check("off", DesktopScreenPolicy.decide(true, false, false, false));
        check("off", DesktopScreenPolicy.decide(false, true, false, false));
        check("off", DesktopScreenPolicy.decide(true, true, false, false));
        check("on", DesktopScreenPolicy.decide(false, false, true, false));
        check("off", DesktopScreenPolicy.decide(false, false, true, true));
        check("on", DesktopScreenPolicy.decide(false, false, false, true));
        check("off", DesktopScreenPolicy.decide(true, false, true, true));
        check("on", DesktopScreenPolicy.connectionMode(46000, 1000, 1000, 0, "on"));
        check("off", DesktopScreenPolicy.connectionMode(46001, 1000, 1000, 0, "on"));
        check("off", DesktopScreenPolicy.connectionMode(20000, 1000, 1000, 0, "off"));
        check("on", DesktopScreenPolicy.connectionMode(47000, 46001, 1000, 0, "on"));
        check("on", DesktopScreenPolicy.connectionMode(47000, 1000, 1000, 50000, "off"));
        check("off", DesktopScreenPolicy.connectionMode(50001, 1000, 1000, 50000, "off"));
        check("http://192.168.1.20:8080", LanAddress.normalize("192.168.1.20"));
        check("http://10.0.0.2:18764", LanAddress.normalize("http://10.0.0.2:18764/"));
        for (String bad : new String[] {"http://8.8.8.8:8080", "file:///data/local", "http://192.168.1.20:8080@8.8.8.8", "http://192.168.1.20:8080/path", "http://192.168.1.20:8080?token=x", "http://192.168.999.1:8080", "http://192.168.1.20:80", "http://192.168.1.020:8080"}) {
            try { LanAddress.normalize(bad); throw new AssertionError("Accepted: " + bad); } catch (IllegalArgumentException expected) { }
        }
        check("{\"a\":1}", EventStream.readEvent(new java.io.ByteArrayInputStream(": comment\r\ndata:{\"a\":1}\r\n\r\n".getBytes(java.nio.charset.StandardCharsets.UTF_8))));
        check("one\ntwo", EventStream.readEvent(new java.io.ByteArrayInputStream("data: one\ndata: two\n\n".getBytes(java.nio.charset.StandardCharsets.UTF_8))));
        for (String incomplete : new String[] {"", "data: {}", "data: {}\n", "data: " + "a".repeat(128 * 1024) + "\n\n"}) {
            try { EventStream.readEvent(new java.io.ByteArrayInputStream(incomplete.getBytes(java.nio.charset.StandardCharsets.UTF_8))); throw new AssertionError("Accepted incomplete/oversized event"); }
            catch (java.io.IOException expected) { }
        }
        if (EventStream.retryDelay(1) != 1000 || EventStream.retryDelay(100) != 15000) throw new AssertionError("Retry bounds");
        System.out.println("PASS: Android power/wake policy, LAN pairing QR, addresses, event framing and retry bounds");
    }
}
