import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import path from 'path';
import { defineConfig, loadEnv } from 'vite';

const GOOGLE_TEST_ADMOB_PREFIX = 'ca-app-pub-3940256099942544';

export default defineConfig(({ mode }) => {
  if (mode === 'release') {
    const env = loadEnv(mode, process.cwd(), '');
    const appId = (env.VITE_ADMOB_APP_ID || process.env.VITE_ADMOB_APP_ID || '').trim();
    const rewardedId = (env.VITE_ADMOB_REWARDED_ID || process.env.VITE_ADMOB_REWARDED_ID || '').trim();
    const interstitialId = (env.VITE_ADMOB_INTERSTITIAL_ID || process.env.VITE_ADMOB_INTERSTITIAL_ID || '').trim();

    const missing: string[] = [];
    if (!appId) missing.push('VITE_ADMOB_APP_ID');
    if (!rewardedId) missing.push('VITE_ADMOB_REWARDED_ID');
    if (!interstitialId) missing.push('VITE_ADMOB_INTERSTITIAL_ID');

    if (missing.length > 0) {
      throw new Error(
        `Release web build aborted: missing production AdMob environment variables (${missing.join(', ')}).`
      );
    }

    if (
      appId.startsWith(GOOGLE_TEST_ADMOB_PREFIX) ||
      rewardedId.startsWith(GOOGLE_TEST_ADMOB_PREFIX) ||
      interstitialId.startsWith(GOOGLE_TEST_ADMOB_PREFIX)
    ) {
      throw new Error(
        'Release web build aborted: Google test AdMob IDs (ca-app-pub-3940256099942544...) are not allowed in release builds.'
      );
    }
  }

  return {
    base: './',
    plugins: [react(), tailwindcss()],
    resolve: {
      alias: {
        '@': path.resolve(__dirname, '.'),
      },
    },
    server: {
      // HMR is disabled in AI Studio via DISABLE_HMR env var.
      // Do not modify—file watching is disabled to prevent flickering during agent edits.
      hmr: process.env.DISABLE_HMR !== 'true',
      // Disable file watching when DISABLE_HMR is true to save CPU during agent edits.
      watch: process.env.DISABLE_HMR === 'true' ? null : {
        ignored: ['**/android/**', '**/dist/**', '**/.git/**', '**/.github/**', '**/*.apk'],
      },
    },
  };
});
