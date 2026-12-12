package com.paneldeck.aida;

import android.content.Context;
import android.graphics.Color;
import android.text.InputType;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;
import org.json.JSONObject;

/** Shared by the first-run flow and the connection settings. */
@android.annotation.SuppressLint("ViewConstructor") // Constructed in code with its connection callback.
final class PairingForm extends LinearLayout {
    interface Listener { void connected(PairingForm source, String endpoint, String token); }
    final EditText address;
    private final EditText code;
    final TextView status;
    private final Button pair, scan;
    private boolean busy;

    void focusCode() { code.requestFocus(); code.selectAll(); }

    PairingForm(MainActivity activity, String addressValue, Listener listener) {
        super(activity); setOrientation(VERTICAL);
        scan = new Button(activity); scan.setText("扫描电脑配对二维码"); addView(scan);
        scan.setOnClickListener(v -> activity.scan(this));
        address = field(activity, "电脑地址（含端口）", InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        address.setText(addressValue); addView(address);
        code = field(activity, "8 位配对码", InputType.TYPE_CLASS_NUMBER); addView(code);
        pair = new Button(activity); pair.setText("配对此电脑"); addView(pair);
        status = new TextView(activity); status.setTextColor(Color.DKGRAY);
        status.setText("在电脑“连接与配对”生成二维码，或手动输入地址和配对码。配对后立即生效。"); addView(status);
        code.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_DONE);
        code.setOnEditorActionListener((v, action, event) -> action == android.view.inputmethod.EditorInfo.IME_ACTION_DONE && pair.performClick());
        pair.setOnClickListener(v -> {
            if (busy || !isEnabled()) return;
            String endpoint;
            try { endpoint = LanAddress.normalize(address.getText().toString()); }
            catch (IllegalArgumentException e) { address.setError(e.getMessage()); return; }
            String digits = code.getText().toString().trim();
            if (!digits.matches("[0-9]{8}")) { code.setError("请输入 8 位配对码"); return; }
            activity.getSystemService(android.view.inputmethod.InputMethodManager.class)
                    .hideSoftInputFromWindow(getWindowToken(), 0);
            busy = true; setEnabled(true); showStatus("正在配对…");
            new Thread(() -> {
                try {
                    String body = new JSONObject().put("code", digits).toString();
                    JSONObject reply = new JSONObject(DesktopLinkService.request(endpoint + "/api/pair", null, body));
                    String token = reply.getString("token");
                    if (!token.matches("[a-fA-F0-9]{64}") || reply.optInt("protocolVersion") != 2)
                        throw new IllegalStateException("电脑返回的配对信息不兼容，请检查电脑端版本");
                    activity.runOnUiThread(() -> {
                        if (!isAttachedToWindow()) return;
                        busy = false; setEnabled(true); address.setText(endpoint); code.setText("");
                        showStatus("配对已保存，正在等待读数。可以关闭此窗口。");
                        listener.connected(this, endpoint, token);
                    });
                } catch (Exception e) {
                    String error = e instanceof IllegalStateException ? e.getMessage()
                            : "无法连接电脑，请检查两端网络、所选地址和电脑防火墙";
                    activity.runOnUiThread(() -> {
                        if (!isAttachedToWindow()) return;
                        busy = false; setEnabled(true); showStatus(error);
                    });
                }
            }, "panel-pairing").start();
        });
    }
    void showStatus(String message) {
        status.setText(message);
        status.post(() -> status.requestRectangleOnScreen(new android.graphics.Rect(0, 0, status.getWidth(), status.getHeight())));
    }
    private EditText field(Context context, String hint, int inputType) {
        EditText input = new EditText(context); input.setSingleLine(); input.setInputType(inputType);
        input.setHint(hint); input.setTextColor(Color.BLACK); input.setHintTextColor(Color.DKGRAY); return input;
    }
    @Override public void setEnabled(boolean enabled) {
        super.setEnabled(enabled);
        for (int i = 0; i < getChildCount(); i++) getChildAt(i).setEnabled(enabled && !busy);
    }
    void scanned(String payload) {
        try {
            String[] fields = LanAddress.pairingFields(payload);
            address.setText(fields[0]); code.setText(fields[1]); pair.performClick();
        } catch (IllegalArgumentException e) { status.setText(e.getMessage()); }
    }
}
