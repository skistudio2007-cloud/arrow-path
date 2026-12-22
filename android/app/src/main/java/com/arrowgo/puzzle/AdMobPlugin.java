package com.arrowgo.puzzle;

import android.app.Activity;
import android.util.Log;
import androidx.annotation.NonNull;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

import com.google.android.gms.ads.AdError;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.FullScreenContentCallback;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.gms.ads.initialization.InitializationStatus;
import com.google.android.gms.ads.initialization.OnInitializationCompleteListener;
import com.google.android.gms.ads.interstitial.InterstitialAd;
import com.google.android.gms.ads.interstitial.InterstitialAdLoadCallback;
import com.google.android.gms.ads.rewarded.RewardedAd;
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback;

import java.util.concurrent.atomic.AtomicBoolean;

@CapacitorPlugin(name = "AdMob")
public class AdMobPlugin extends Plugin {

    private static final String TAG = "AdMobPlugin";

    private boolean isInitialized = false;

    @PluginMethod
    public void getBuildConfig(PluginCall call) {
        JSObject ret = new JSObject();
        ret.put("isDebug", BuildConfig.DEBUG);
        call.resolve(ret);
    }

    @PluginMethod
    public void initialize(PluginCall call) {
        Activity activity = getActivity();
        if (activity == null) {
            call.reject("Activity is null");
            return;
        }

        MobileAds.initialize(activity, new OnInitializationCompleteListener() {
            @Override
            public void onInitializationComplete(@NonNull InitializationStatus initializationStatus) {
                isInitialized = true;
                Log.d(TAG, "Google Mobile Ads initialized successfully");
                JSObject ret = new JSObject();
                ret.put("initialized", true);
                call.resolve(ret);
            }
        });
    }

    @PluginMethod
    public void showRewardedVideo(PluginCall call) {
        Activity activity = getActivity();
        if (activity == null || activity.isFinishing() || activity.isDestroyed()) {
            call.reject("Activity unavailable");
            return;
        }

        String configuredId = BuildConfig.ADMOB_REWARDED_ID;
        if (configuredId == null || configuredId.trim().isEmpty()) {
            call.reject("Rewarded ad unit ID is not configured");
            return;
        }

        String adUnitId = configuredId;
        if (BuildConfig.DEBUG) {
            String requestedId = call.getString("adUnitId");
            if (requestedId != null && !requestedId.trim().isEmpty()) {
                adUnitId = requestedId.trim();
            }
        }

        final String finalAdUnitId = adUnitId;
        final AtomicBoolean settled = new AtomicBoolean(false);
        final AtomicBoolean rewardEarned = new AtomicBoolean(false);
        AdRequest adRequest = new AdRequest.Builder().build();

        activity.runOnUiThread(() -> {
            RewardedAd.load(activity, finalAdUnitId, adRequest, new RewardedAdLoadCallback() {
                @Override
                public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                    Log.e(TAG, "Rewarded ad failed to load: " + loadAdError.getMessage());
                    if (settled.compareAndSet(false, true)) {
                        call.reject("Failed to load rewarded ad: " + loadAdError.getMessage(), String.valueOf(loadAdError.getCode()));
                    }
                }

                @Override
                public void onAdLoaded(@NonNull RewardedAd rewardedAd) {
                    Log.d(TAG, "Rewarded ad loaded successfully");
                    if (activity.isFinishing() || activity.isDestroyed()) {
                        if (settled.compareAndSet(false, true)) {
                            call.reject("Activity closed before ad could be shown");
                        }
                        return;
                    }

                    rewardedAd.setFullScreenContentCallback(new FullScreenContentCallback() {
                        @Override
                        public void onAdShowedFullScreenContent() {
                            Log.d(TAG, "Rewarded ad displayed full screen");
                        }

                        @Override
                        public void onAdFailedToShowFullScreenContent(@NonNull AdError adError) {
                            Log.e(TAG, "Rewarded ad failed to show: " + adError.getMessage());
                            if (settled.compareAndSet(false, true)) {
                                call.reject("Failed to show rewarded ad: " + adError.getMessage());
                            }
                        }

                        @Override
                        public void onAdDismissedFullScreenContent() {
                            Log.d(TAG, "Rewarded ad dismissed (rewardEarned=" + rewardEarned.get() + ")");
                            if (settled.compareAndSet(false, true)) {
                                JSObject ret = new JSObject();
                                ret.put("rewarded", rewardEarned.get());
                                call.resolve(ret);
                            }
                        }
                    });

                    rewardedAd.show(activity, rewardItem -> {
                        if (rewardEarned.compareAndSet(false, true)) {
                            Log.d(TAG, "User earned reward once: " + rewardItem.getAmount() + " " + rewardItem.getType());
                        }
                    });
                }
            });
        });
    }

    @PluginMethod
    public void showInterstitial(PluginCall call) {
        Activity activity = getActivity();
        if (activity == null || activity.isFinishing() || activity.isDestroyed()) {
            call.reject("Activity unavailable");
            return;
        }

        String configuredId = BuildConfig.ADMOB_INTERSTITIAL_ID;
        if (configuredId == null || configuredId.trim().isEmpty()) {
            call.reject("Interstitial ad unit ID is not configured");
            return;
        }

        String adUnitId = configuredId;
        if (BuildConfig.DEBUG) {
            String requestedId = call.getString("adUnitId");
            if (requestedId != null && !requestedId.trim().isEmpty()) {
                adUnitId = requestedId.trim();
            }
        }

        final String finalAdUnitId = adUnitId;
        final AtomicBoolean settled = new AtomicBoolean(false);
        AdRequest adRequest = new AdRequest.Builder().build();

        activity.runOnUiThread(() -> {
            InterstitialAd.load(activity, finalAdUnitId, adRequest, new InterstitialAdLoadCallback() {
                @Override
                public void onAdLoaded(@NonNull InterstitialAd interstitialAd) {
                    Log.d(TAG, "Interstitial ad loaded successfully");
                    if (activity.isFinishing() || activity.isDestroyed()) {
                        if (settled.compareAndSet(false, true)) {
                            call.reject("Activity closed before interstitial could be shown");
                        }
                        return;
                    }

                    interstitialAd.setFullScreenContentCallback(new FullScreenContentCallback() {
                        @Override
                        public void onAdDismissedFullScreenContent() {
                            Log.d(TAG, "Interstitial ad dismissed");
                            if (settled.compareAndSet(false, true)) {
                                JSObject ret = new JSObject();
                                ret.put("dismissed", true);
                                call.resolve(ret);
                            }
                        }

                        @Override
                        public void onAdFailedToShowFullScreenContent(@NonNull AdError adError) {
                            Log.e(TAG, "Interstitial ad failed to show: " + adError.getMessage());
                            if (settled.compareAndSet(false, true)) {
                                call.reject("Failed to show interstitial: " + adError.getMessage());
                            }
                        }
                    });

                    interstitialAd.show(activity);
                }

                @Override
                public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                    Log.e(TAG, "Interstitial ad failed to load: " + loadAdError.getMessage());
                    if (settled.compareAndSet(false, true)) {
                        call.reject("Failed to load interstitial: " + loadAdError.getMessage(), String.valueOf(loadAdError.getCode()));
                    }
                }
            });
        });
    }
}
