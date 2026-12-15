package com.rushingtech.reel;

import android.app.Activity;

import com.google.android.play.core.review.ReviewInfo;
import com.google.android.play.core.review.ReviewManager;
import com.google.android.play.core.review.ReviewManagerFactory;

/** Google Play's in-app review for Reel Empire (Game/UI/Hud.Rate.cs). Play decides whether the card actually shows. */
public final class HarbourReview {
    private HarbourReview() {}

    /** 0 while a request is under way, 1 once Play's flow was launched, -1 if Play couldn't prepare it. */
    private static volatile int sState = -1;

    public static int state() { return sState; }

    public static void ask(final Activity activity) {
        sState = 0;
        activity.runOnUiThread(() -> {
            try {
                final ReviewManager manager = ReviewManagerFactory.create(activity);
                manager.requestReviewFlow().addOnCompleteListener(task -> {
                    if (!task.isSuccessful()) { sState = -1; return; }
                    ReviewInfo info = task.getResult();
                    sState = 1;   // counted as Play is handed the card, so leaving mid-review still counts it
                    manager.launchReviewFlow(activity, info);
                });
            } catch (Throwable ignored) {
                sState = -1;
            }
        });
    }
}
