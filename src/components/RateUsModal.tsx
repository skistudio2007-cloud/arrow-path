import React, { useState, useEffect } from 'react';
import { X, CheckCircle2, MessageSquareHeart, Sparkles } from 'lucide-react';
import { motion, AnimatePresence } from 'motion/react';
import { soundManager } from '../utils/audio';
import { LanguageCode, t, TranslationKey } from '../utils/translations';

export interface EmojiRatingOption {
  value: number;
  emoji: string;
  labelKey: TranslationKey;
  subtextKey: TranslationKey;
  accentBg: string;
  accentRing: string;
  accentText: string;
  glow: string;
}

export const EMOJI_RATINGS: EmojiRatingOption[] = [
  {
    value: 1,
    emoji: '😢',
    labelKey: 'rateSadLabel',
    subtextKey: 'rateSadDesc',
    accentBg: 'bg-rose-100 dark:bg-rose-950/60',
    accentRing: 'ring-rose-400 border-rose-400',
    accentText: 'text-rose-600 dark:text-rose-400',
    glow: 'rgba(244, 63, 94, 0.28)',
  },
  {
    value: 2,
    emoji: '😕',
    labelKey: 'ratePoorLabel',
    subtextKey: 'ratePoorDesc',
    accentBg: 'bg-orange-100 dark:bg-orange-950/60',
    accentRing: 'ring-orange-400 border-orange-400',
    accentText: 'text-orange-600 dark:text-orange-400',
    glow: 'rgba(249, 115, 22, 0.28)',
  },
  {
    value: 3,
    emoji: '😐',
    labelKey: 'rateOkayLabel',
    subtextKey: 'rateOkayDesc',
    accentBg: 'bg-amber-100 dark:bg-amber-950/60',
    accentRing: 'ring-amber-400 border-amber-400',
    accentText: 'text-amber-600 dark:text-amber-400',
    glow: 'rgba(245, 158, 11, 0.28)',
  },
  {
    value: 4,
    emoji: '😊',
    labelKey: 'rateHappyLabel',
    subtextKey: 'rateHappyDesc',
    accentBg: 'bg-sky-100 dark:bg-sky-950/60',
    accentRing: 'ring-sky-400 border-sky-400',
    accentText: 'text-sky-600 dark:text-sky-400',
    glow: 'rgba(14, 165, 233, 0.28)',
  },
  {
    value: 5,
    emoji: '🤩',
    labelKey: 'rateSuperLabel',
    subtextKey: 'rateSuperDesc',
    accentBg: 'bg-indigo-100 dark:bg-indigo-950/60',
    accentRing: 'ring-[#5266fc] border-[#5266fc]',
    accentText: 'text-[#5266fc] dark:text-indigo-400',
    glow: 'rgba(82, 102, 252, 0.34)',
  },
];

interface RateUsModalProps {
  isOpen: boolean;
  isDarkMode?: boolean;
  lang?: LanguageCode;
  onClose: () => void;
  onSubmitted?: (rating: number) => void;
  onOpenWriteUs?: (rating: number) => void;
}

export const RateUsModal: React.FC<RateUsModalProps> = ({
  isOpen,
  isDarkMode = false,
  lang = 'en',
  onClose,
  onSubmitted,
  onOpenWriteUs,
}) => {
  const [selectedRating, setSelectedRating] = useState<number | null>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_user_rating');
      if (saved) {
        const parsed = parseInt(saved, 10);
        if (parsed >= 1 && parsed <= 5) return parsed;
      }
    } catch {}
    return null;
  });
  const [isSubmitted, setIsSubmitted] = useState(false);

  useEffect(() => {
    if (isOpen) {
      setIsSubmitted(false);
    }
  }, [isOpen]);

  const activeOption =
    EMOJI_RATINGS.find((o) => o.value === selectedRating) ?? null;

  const handleSelectEmoji = (val: number) => {
    soundManager.playTap();
    setSelectedRating(val);
  };

  const handleSubmit = () => {
    if (selectedRating === null) return;
    try {
      localStorage.setItem('arrowgo_user_rating', String(selectedRating));
      localStorage.setItem('arrowgo_rate_us_prompted', 'true');
    } catch {}

    if (selectedRating >= 4) {
      soundManager.playSuccess();
    } else {
      soundManager.playTap();
    }

    setIsSubmitted(true);
    onSubmitted?.(selectedRating);
  };

  const handleDismiss = () => {
    try {
      localStorage.setItem('arrowgo_rate_us_prompted', 'true');
    } catch {}
    onClose();
  };

  return (
    <AnimatePresence>
      {isOpen && (
        <div
          id="rate-us-modal-backdrop"
          className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50 backdrop-blur-xs select-none"
        >
          <motion.div
            id="rate-us-modal"
            initial={{ opacity: 0, scale: 0.9, y: 14 }}
            animate={{ opacity: 1, scale: 1, y: 0 }}
            exit={{ opacity: 0, scale: 0.9, y: 14 }}
            transition={{ type: 'spring', damping: 24, stiffness: 330 }}
            className={`w-full max-w-sm rounded-3xl p-6 shadow-2xl border relative overflow-hidden text-center ${
              isDarkMode
                ? 'bg-[#151d2f] border-[#26324b] text-white'
                : 'bg-gradient-to-b from-white via-[#f8faff] to-[#eef3fd] border-[#dce5f7] text-[#1e2746]'
            }`}
          >
            {/* Close Button */}
            <button
              type="button"
              id="btn-close-rate-us"
              onClick={handleDismiss}
              aria-label="Close rate dialog"
              className={`absolute top-4 right-4 w-8 h-8 rounded-full flex items-center justify-center transition-colors cursor-pointer ${
                isDarkMode
                  ? 'bg-slate-800 hover:bg-slate-700 text-slate-300'
                  : 'bg-neutral-100 hover:bg-neutral-200 text-neutral-500'
              }`}
            >
              <X className="w-4 h-4" />
            </button>

            {isSubmitted && activeOption ? (
              <motion.div
                initial={{ opacity: 0, scale: 0.9 }}
                animate={{ opacity: 1, scale: 1 }}
                className="py-4 flex flex-col items-center"
              >
                <motion.div
                  animate={{ scale: [1, 1.15, 1], rotate: [0, -6, 6, 0] }}
                  transition={{ duration: 0.6 }}
                  className="w-20 h-20 rounded-full flex items-center justify-center text-5xl mb-3 shadow-md bg-emerald-100 dark:bg-emerald-950/50 border border-emerald-300/70"
                >
                  {activeOption.emoji}
                </motion.div>

                <div className="flex items-center gap-1.5 text-emerald-600 dark:text-emerald-400 font-extrabold text-xs uppercase tracking-wider mb-1">
                  <CheckCircle2 className="w-4 h-4" />
                  <span>{t(lang, 'feedbackSavedTitle')}</span>
                </div>

                <h2 className="text-xl font-extrabold tracking-tight">
                  {t(lang, 'thankYouTitle')}
                </h2>
                <p
                  className={`text-xs mt-1.5 leading-relaxed max-w-[260px] ${
                    isDarkMode ? 'text-slate-300' : 'text-[#667494]'
                  }`}
                >
                  {activeOption.value >= 4
                    ? t(lang, 'rateHappyThanksDesc')
                    : t(lang, 'rateSadThanksDesc')}
                </p>

                <div className="w-full flex flex-col gap-2 mt-5">
                  {activeOption.value <= 3 && onOpenWriteUs && (
                    <button
                      type="button"
                      id="btn-rate-write-feedback"
                      onClick={() => {
                        onClose();
                        onOpenWriteUs(activeOption.value);
                      }}
                      className="w-full py-3 rounded-full bg-[#5266fc] hover:bg-[#4357ee] text-white font-bold text-sm shadow-md active:scale-96 transition-all cursor-pointer flex items-center justify-center gap-2"
                    >
                      <MessageSquareHeart className="w-4 h-4" />
                      <span>{t(lang, 'writeFeedbackBtn')}</span>
                    </button>
                  )}
                  <button
                    type="button"
                    id="btn-rate-done"
                    onClick={onClose}
                    className={`w-full py-3 rounded-full font-bold text-sm transition-all cursor-pointer active:scale-96 ${
                      activeOption.value >= 4
                        ? 'bg-[#5266fc] hover:bg-[#4357ee] text-white shadow-md'
                        : isDarkMode
                        ? 'bg-slate-800 hover:bg-slate-700 text-slate-200'
                        : 'bg-white border border-[#dce4f5] text-[#3a476b] hover:bg-[#f2f6ff]'
                    }`}
                  >
                    {t(lang, 'continuePlayingBtn')}
                  </button>
                </div>
              </motion.div>
            ) : (
              <>
                {/* Live Animated Hero Emoji Circle */}
                <div className="flex flex-col items-center pt-1">
                  <motion.div
                    key={activeOption ? activeOption.value : 'idle'}
                    initial={{ scale: 0.7, rotate: -8 }}
                    animate={{
                      scale: [1, 1.08, 1],
                      rotate: activeOption ? [0, -5, 5, 0] : [-3, 3, -3],
                    }}
                    transition={{
                      scale: { duration: 1.8, repeat: Infinity, ease: 'easeInOut' },
                      rotate: { duration: 2.2, repeat: Infinity, ease: 'easeInOut' },
                    }}
                    className={`w-20 h-20 rounded-full flex items-center justify-center text-5xl border-2 transition-colors ${
                      activeOption
                        ? `${activeOption.accentBg} ${activeOption.accentRing}`
                        : isDarkMode
                        ? 'bg-slate-800/90 border-slate-700'
                        : 'bg-[#edf2fd] border-[#d3dff8]'
                    }`}
                    style={{
                      boxShadow: activeOption
                        ? `0 10px 24px -4px ${activeOption.glow}`
                        : '0 8px 20px -6px rgba(82, 102, 252, 0.2)',
                    }}
                  >
                    <span className="leading-none">
                      {activeOption ? activeOption.emoji : '😊'}
                    </span>
                  </motion.div>

                  <h2 className="text-xl font-extrabold tracking-tight mt-3">
                    {t(lang, 'rateUsTitle')}
                  </h2>
                  <p
                    className={`text-xs font-medium mt-1 min-h-[18px] transition-colors ${
                      activeOption
                        ? activeOption.accentText
                        : isDarkMode
                        ? 'text-slate-400'
                        : 'text-[#6c7996]'
                    }`}
                  >
                    {activeOption
                      ? `${t(lang, activeOption.labelKey)} — ${t(lang, activeOption.subtextKey)}`
                      : t(lang, 'rateUsPrompt')}
                  </p>
                  <span
                    className={`text-[10px] font-semibold mt-1 ${
                      isDarkMode ? 'text-slate-500' : 'text-[#8c99b5]'
                    }`}
                  >
                    {t(lang, 'rateUsLocalNote')}
                  </span>
                </div>

                {/* Live 5-Emoji Scale: Sad -> Happy */}
                <div className="grid grid-cols-5 gap-2 my-5">
                  {EMOJI_RATINGS.map((option, idx) => {
                    const isSelected = selectedRating === option.value;
                    return (
                      <motion.button
                        key={option.value}
                        type="button"
                        id={`btn-rate-emoji-${option.value}`}
                        onClick={() => handleSelectEmoji(option.value)}
                        whileHover={{ scale: 1.14, y: -3 }}
                        whileTap={{ scale: 0.9 }}
                        animate={
                          isSelected
                            ? {
                                scale: [1.1, 1.18, 1.1],
                                y: -4,
                              }
                            : {
                                y: [0, -2, 0],
                                scale: 1,
                              }
                        }
                        transition={
                          isSelected
                            ? { duration: 1.1, repeat: Infinity, ease: 'easeInOut' }
                            : {
                                duration: 2.2,
                                delay: idx * 0.16,
                                repeat: Infinity,
                                ease: 'easeInOut',
                              }
                        }
                        aria-label={`${option.value}/5 ${t(lang, option.labelKey)}`}
                        className={`flex flex-col items-center justify-center py-2.5 rounded-2xl border-2 cursor-pointer transition-colors ${
                          isSelected
                            ? `${option.accentBg} ${option.accentRing} ring-2 shadow-md`
                            : isDarkMode
                            ? 'bg-slate-800/70 border-slate-700/80 hover:border-slate-500'
                            : 'bg-white border-[#e2e9f7] hover:border-[#b7c8f8] shadow-2xs'
                        }`}
                      >
                        <span className="text-2xl sm:text-[28px] leading-none">
                          {option.emoji}
                        </span>
                      </motion.button>
                    );
                  })}
                </div>

                {/* Scale Endpoints Helper */}
                <div
                  className={`flex items-center justify-between text-[10px] font-bold uppercase tracking-wider px-1 -mt-2 mb-4 ${
                    isDarkMode ? 'text-slate-500' : 'text-[#8c99b5]'
                  }`}
                >
                  <span>{t(lang, 'sadLabel')}</span>
                  <span>{t(lang, 'happyLabel')}</span>
                </div>

                {/* Actions */}
                <div className="flex flex-col gap-2">
                  <button
                    type="button"
                    id="btn-submit-rate-us"
                    disabled={selectedRating === null}
                    onClick={handleSubmit}
                    className={`w-full py-3.5 rounded-full font-extrabold text-sm transition-all flex items-center justify-center gap-1.5 ${
                      selectedRating !== null
                        ? 'bg-gradient-to-r from-[#5367fc] to-[#4357ee] hover:opacity-95 text-white shadow-md cursor-pointer active:scale-96'
                        : isDarkMode
                        ? 'bg-slate-800 text-slate-500 cursor-not-allowed'
                        : 'bg-[#e3e9f6] text-[#98a4be] cursor-not-allowed'
                    }`}
                  >
                    <Sparkles className="w-4 h-4" />
                    <span>{t(lang, 'saveFeedbackBtn')}</span>
                  </button>

                  <button
                    type="button"
                    id="btn-later-rate-us"
                    onClick={handleDismiss}
                    className={`w-full py-2 text-xs font-bold transition-colors cursor-pointer ${
                      isDarkMode
                        ? 'text-slate-400 hover:text-slate-200'
                        : 'text-[#7c89a6] hover:text-[#384461]'
                    }`}
                  >
                    {t(lang, 'maybeLaterBtn')}
                  </button>
                </div>
              </>
            )}
          </motion.div>
        </div>
      )}
    </AnimatePresence>
  );
};
