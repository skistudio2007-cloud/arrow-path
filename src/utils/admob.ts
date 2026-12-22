/// <reference types="vite/client" />

export const IS_DEBUG_WEB_BUILD =
  import.meta.env?.DEV === true || import.meta.env?.MODE === 'debug';

export const GOOGLE_ADMOB_TEST_IDS = IS_DEBUG_WEB_BUILD
  ? {
      APP_ID: 'ca-app-pub-3940256099942544~3347511713',
      REWARDED_VIDEO: 'ca-app-pub-3940256099942544/5224354917',
      INTERSTITIAL: 'ca-app-pub-3940256099942544/1033173712',
      BANNER: 'ca-app-pub-3940256099942544/6300978111',
      REWARDED_INTERSTITIAL: 'ca-app-pub-3940256099942544/5354046379',
    }
  : {
      APP_ID: '',
      REWARDED_VIDEO: '',
      INTERSTITIAL: '',
      BANNER: '',
      REWARDED_INTERSTITIAL: '',
    };

export function getConfiguredAdMobIds() {
  if (IS_DEBUG_WEB_BUILD) {
    return {
      appId: GOOGLE_ADMOB_TEST_IDS.APP_ID,
      rewardedId: GOOGLE_ADMOB_TEST_IDS.REWARDED_VIDEO,
      interstitialId: GOOGLE_ADMOB_TEST_IDS.INTERSTITIAL,
    };
  }

  const appId =
    typeof import.meta.env !== 'undefined'
      ? String(import.meta.env.VITE_ADMOB_APP_ID || '').trim()
      : '';
  const rewardedId =
    typeof import.meta.env !== 'undefined'
      ? String(import.meta.env.VITE_ADMOB_REWARDED_ID || '').trim()
      : '';
  const interstitialId =
    typeof import.meta.env !== 'undefined'
      ? String(import.meta.env.VITE_ADMOB_INTERSTITIAL_ID || '').trim()
      : '';

  return {
    appId: appId.startsWith('ca-app-pub-3940256099942544') ? '' : appId,
    rewardedId: rewardedId.startsWith('ca-app-pub-3940256099942544') ? '' : rewardedId,
    interstitialId: interstitialId.startsWith('ca-app-pub-3940256099942544') ? '' : interstitialId,
  };
}

/**
 * Checks whether an interstitial ad should be triggered for a completed level.
 * Triggers on level 15, 20, 25, 30, 35, 40, ... (multiples of 5 starting from 15).
 */
export function shouldTriggerInterstitial(levelId: number): boolean {
  return levelId >= 15 && levelId % 5 === 0;
}
