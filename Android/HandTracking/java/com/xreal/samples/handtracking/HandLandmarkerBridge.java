package com.xreal.samples.handtracking;

import android.content.Context;
import android.graphics.Bitmap;
import android.os.SystemClock;
import android.util.Log;

import com.google.mediapipe.framework.image.BitmapImageBuilder;
import com.google.mediapipe.framework.image.MPImage;
import com.google.mediapipe.tasks.components.containers.Category;
import com.google.mediapipe.tasks.components.containers.Landmark;
import com.google.mediapipe.tasks.components.containers.NormalizedLandmark;
import com.google.mediapipe.tasks.core.BaseOptions;
import com.google.mediapipe.tasks.vision.core.RunningMode;
import com.google.mediapipe.tasks.vision.handlandmarker.HandLandmarker;
import com.google.mediapipe.tasks.vision.handlandmarker.HandLandmarkerResult;

import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

public final class HandLandmarkerBridge {
    private static final int JOINTS = 21;
    private static final int HAND_STRIDE = 1 + JOINTS * 5;
    private static final int HAND_COUNT = 2;
    private final ExecutorService worker = Executors.newSingleThreadExecutor();
    private HandLandmarker detector;
    private long lastTimestamp;
    private boolean ready;
    private boolean busy;
    private boolean closed;
    private String error;
    private float[] result;

    public HandLandmarkerBridge(Context context) {
        Context application = context.getApplicationContext();
        worker.execute(() -> {
            try {
                BaseOptions base = BaseOptions.builder().setModelAssetPath("hand_landmarker.task").build();
                HandLandmarker.HandLandmarkerOptions options = HandLandmarker.HandLandmarkerOptions.builder()
                    .setBaseOptions(base).setRunningMode(RunningMode.VIDEO).setNumHands(HAND_COUNT).build();
                detector = HandLandmarker.createFromOptions(application, options);
                synchronized (this) {
                    ready = true;
                }
            } catch (RuntimeException | LinkageError exception) {
                reportError(exception);
            }
        });
    }

    public synchronized boolean canSubmit() {
        return ready && !closed && !busy && error == null;
    }

    public synchronized void submit(int[] pixels, int width, int height) {
        if (!canSubmit())
            return;
        busy = true;
        worker.execute(() -> detect(pixels, width, height));
    }

    private void detect(int[] pixels, int width, int height) {
        try {
            Bitmap frame = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
            frame.setPixels(pixels, 0, width, 0, 0, width, height);
            MPImage image = new BitmapImageBuilder(frame).build();
            long timestamp = Math.max(lastTimestamp + 1, SystemClock.uptimeMillis());
            lastTimestamp = timestamp;
            float[] data;
            try {
                data = encode(detector.detectForVideo(image, timestamp));
            } finally {
                image.close();
            }
            synchronized (this) {
                result = data;
            }
        } catch (RuntimeException | LinkageError exception) {
            reportError(exception);
        } finally {
            synchronized (this) {
                busy = false;
            }
        }
    }

    private static float[] encode(HandLandmarkerResult detection) {
        // The packet always has one left slot and one right slot.
        float[] data = new float[HAND_COUNT * HAND_STRIDE];
        int count = Math.min(HAND_COUNT, Math.min(detection.landmarks().size(),
            Math.min(detection.worldLandmarks().size(), detection.handedness().size())));
        int[] assigned = { -1, -1 };
        float[] scores = new float[HAND_COUNT];
        for (int hand = 0; hand < count; hand++) {
            List<Category> categories = detection.handedness().get(hand);
            if (categories.isEmpty() || detection.landmarks().get(hand).size() != JOINTS
                    || detection.worldLandmarks().get(hand).size() != JOINTS)
                continue;

            Category label = categories.get(0);
            int slot = "Right".equalsIgnoreCase(label.categoryName()) ? 1 : 0;
            int other = 1 - slot;
            if (assigned[slot] == -1 || label.score() > scores[slot]) {
                if (assigned[slot] != -1)
                    assigned[other] = assigned[slot];
                assigned[slot] = hand;
                scores[slot] = label.score();
            } else {
                assigned[other] = hand;
            }
        }

        for (int slot = 0; slot < HAND_COUNT; slot++) {
            int hand = assigned[slot];
            if (hand != -1)
                encodeHand(data, slot * HAND_STRIDE, detection.landmarks().get(hand), detection.worldLandmarks().get(hand));
        }
        return data;
    }

    private static void encodeHand(float[] data, int start, List<NormalizedLandmark> image, List<Landmark> world) {
        data[start] = 1;
        for (int i = 0; i < JOINTS; ++i) {
            int offset = start + 1 + i * 5;
            data[offset] = image.get(i).x();
            data[offset + 1] = image.get(i).y();
            data[offset + 2] = world.get(i).x();
            data[offset + 3] = world.get(i).y();
            data[offset + 4] = world.get(i).z();
        }
    }

    public synchronized float[] poll() {
        float[] latest = result;
        result = null;
        return latest;
    }

    public synchronized String getError() {
        return error;
    }

    private synchronized void reportError(Throwable exception) {
        error = exception.getMessage() == null ? exception.getClass().getSimpleName() : exception.getMessage();
        Log.e("XrealCameraHands", "Hand landmarker failed", exception);
    }

    public synchronized void close() {
        if (closed)
            return;
        closed = true;
        worker.execute(() -> {
            if (detector != null)
                detector.close();
        });
        worker.shutdown();
    }
}
