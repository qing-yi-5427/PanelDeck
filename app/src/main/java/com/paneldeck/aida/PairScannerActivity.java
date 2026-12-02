package com.paneldeck.aida;

import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.hardware.Camera;
import android.os.Bundle;
import android.view.Gravity;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.widget.FrameLayout;
import android.widget.TextView;
import android.widget.Toast;
import com.google.zxing.BinaryBitmap;
import com.google.zxing.PlanarYUVLuminanceSource;
import com.google.zxing.ReaderException;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/** The camera is owned only while the scanner is visible. Preview frames stay on device. */
@SuppressWarnings("deprecation")
public final class PairScannerActivity extends Activity implements SurfaceHolder.Callback {
    private final ExecutorService decoder = Executors.newSingleThreadExecutor();
    private final QRCodeReader reader = new QRCodeReader();
    private SurfaceView preview;
    private Camera camera;
    private boolean resumed, ready;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        FrameLayout root = new FrameLayout(this);
        preview = new SurfaceView(this);
        preview.getHolder().addCallback(this);
        root.addView(preview);
        TextView hint = new TextView(this);
        hint.setText("对准电脑上显示的曜屏配对码");
        hint.setTextSize(18); hint.setGravity(Gravity.CENTER);
        hint.setTextColor(Color.WHITE); hint.setBackgroundColor(0xbb111111);
        hint.setPadding(20, 24, 20, 24);
        root.addView(hint, new FrameLayout.LayoutParams(-1, -2, Gravity.BOTTOM));
        setContentView(root);
        if (checkSelfPermission(Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED)
            requestPermissions(new String[]{Manifest.permission.CAMERA}, 1);
    }

    @Override public void onRequestPermissionsResult(int request, String[] permissions, int[] results) {
        super.onRequestPermissionsResult(request, permissions, results);
        if (request == 1 && results.length > 0 && results[0] == PackageManager.PERMISSION_GRANTED) open();
        else fail("可返回手动输入电脑地址与配对码");
    }
    @Override protected void onResume() { super.onResume(); resumed = true; open(); }
    @Override protected void onPause() { resumed = false; close(); super.onPause(); }
    @Override protected void onDestroy() { decoder.shutdownNow(); super.onDestroy(); }
    @Override public void surfaceCreated(SurfaceHolder holder) { ready = true; open(); }
    @Override public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) { }
    @Override public void surfaceDestroyed(SurfaceHolder holder) { ready = false; close(); }

    private void open() {
        if (!resumed || !ready || camera != null || checkSelfPermission(Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) return;
        try {
            int id = 0;
            Camera.CameraInfo info = new Camera.CameraInfo();
            for (int i = 0; i < Camera.getNumberOfCameras(); i++) {
                Camera.getCameraInfo(i, info);
                if (info.facing == Camera.CameraInfo.CAMERA_FACING_BACK) { id = i; break; }
            }
            Camera.getCameraInfo(id, info);
            camera = Camera.open(id);
            Camera.Parameters params = camera.getParameters();
            if (params.getSupportedFocusModes().contains(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE))
                params.setFocusMode(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE);
            for (Camera.Size s : params.getSupportedPreviewSizes())
                if (s.width == 1280 && s.height == 720) { params.setPreviewSize(s.width, s.height); break; }
            camera.setParameters(params);
            int rotation = getWindowManager().getDefaultDisplay().getRotation() * 90;
            camera.setDisplayOrientation(info.facing == Camera.CameraInfo.CAMERA_FACING_FRONT
                    ? (360 - ((info.orientation + rotation) % 360)) % 360 : (info.orientation - rotation + 360) % 360);
            camera.setPreviewDisplay(preview.getHolder());
            camera.startPreview();
            nextFrame(camera);
        } catch (Exception e) { close(); fail("相机不可用，请手动输入电脑地址与配对码"); }
    }
    private void nextFrame(Camera source) {
        if (camera != source || !resumed || isFinishing()) return;
        source.setOneShotPreviewCallback((frame, c) -> {
            if (camera != c || frame == null || decoder.isShutdown()) return;
            Camera.Size size = c.getParameters().getPreviewSize();
            decoder.execute(() -> {
                String result = null;
                try {
                    var luminance = new PlanarYUVLuminanceSource(frame, size.width, size.height, 0, 0, size.width, size.height, false);
                    String text = reader.decode(new BinaryBitmap(new HybridBinarizer(luminance))).getText();
                    if (text.startsWith(LanAddress.QR_PREFIX)) result = text;
                } catch (ReaderException ignored) { }
                finally { reader.reset(); }
                String found = result;
                runOnUiThread(() -> {
                    if (camera != c || !resumed || isFinishing()) return;
                    if (found == null) nextFrame(c);
                    else { setResult(RESULT_OK, new Intent().putExtra("pairing", found)); finish(); }
                });
            });
        });
    }
    private void close() {
        if (camera == null) return;
        Camera old = camera; camera = null;
        try { old.setOneShotPreviewCallback(null); old.stopPreview(); } catch (RuntimeException ignored) { }
        old.release();
    }
    private void fail(String message) { Toast.makeText(this, message, Toast.LENGTH_LONG).show(); finish(); }
}
