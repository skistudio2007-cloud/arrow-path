import React, { useState, useEffect } from 'react';
import { X, Send, Copy, Check, Mail } from 'lucide-react';
import { motion, AnimatePresence } from 'motion/react';
import { soundManager } from '../utils/audio';

const SUPPORT_EMAIL = 'support@arrowgo.app';

const TOPICS = [
  'Feedback',
  'Bug / Issue',
  'Level Suggestion',
  'Other',
] as const;

type FeedbackTopic = (typeof TOPICS)[number];

interface WriteUsModalProps {
  isOpen: boolean;
  isDarkMode?: boolean;
  initialMoodRating?: number | null;
  onClose: () => void;
  onSent?: () => void;
}

export const WriteUsModal: React.FC<WriteUsModalProps> = ({
  isOpen,
  isDarkMode = false,
  initialMoodRating = null,
  onClose,
  onSent,
}) => {
  const [topic, setTopic] = useState<FeedbackTopic>('Feedback');
  const [message, setMessage] = useState('');
  const [copied, setCopied] = useState(false);
  const [submitted, setSubmitted] = useState(false);

  useEffect(() => {
    if (isOpen) {
      setSubmitted(false);
      setCopied(false);
      if (initialMoodRating !== null && initialMoodRating <= 3) {
        setTopic('Bug / Issue');
      } else {
        setTopic('Feedback');
      }
    }
  }, [isOpen, initialMoodRating]);

  const handleCopyEmail = async () => {
    soundManager.playTap();
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(SUPPORT_EMAIL);
      }
    } catch {}
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  const handleSend = () => {
    const trimmed = message.trim();
    if (!trimmed) return;
    soundManager.playSuccess();

    const moodNote =
      initialMoodRating !== null ? ` (Mood Rating: ${initialMoodRating}/5)` : '';
    const subject = encodeURIComponent(`Arrow Go - ${topic}${moodNote}`);
    const body = encodeURIComponent(trimmed);

    try {
      const mailtoUrl = `mailto:${SUPPORT_EMAIL}?subject=${subject}&body=${body}`;
      window.open(mailtoUrl, '_blank');
    } catch {}

    setSubmitted(true);
    setMessage('');
    onSent?.();
  };

  return (
    <AnimatePresence>
      {isOpen && (
        <div
          id="write-us-modal-backdrop"
          className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50 backdrop-blur-xs select-none"
        >
          <motion.div
            id="write-us-modal"
            initial={{ opacity: 0, scale: 0.9, y: 14 }}
            animate={{ opacity: 1, scale: 1, y: 0 }}
            exit={{ opacity: 0, scale: 0.9, y: 14 }}
            transition={{ type: 'spring', damping: 24, stiffness: 330 }}
            className={`w-full max-w-sm rounded-3xl p-5 shadow-2xl border relative overflow-hidden ${
              isDarkMode
                ? 'bg-[#151d2f] border-[#26324b] text-white'
                : 'bg-gradient-to-b from-white via-[#f8faff] to-[#eef3fd] border-[#dce5f7] text-[#1e2746]'
            }`}
          >
            {/* Close Button */}
            <button
              type="button"
              id="btn-close-write-us"
              onClick={onClose}
              aria-label="Close write us dialog"
              className={`absolute top-4 right-4 w-8 h-8 rounded-full flex items-center justify-center transition-colors cursor-pointer ${
                isDarkMode
                  ? 'bg-slate-800 hover:bg-slate-700 text-slate-300'
                  : 'bg-neutral-100 hover:bg-neutral-200 text-neutral-500'
              }`}
            >
              <X className="w-4 h-4" />
            </button>

            {submitted ? (
              <div className="py-5 text-center flex flex-col items-center">
                <div className="w-16 h-16 rounded-full bg-emerald-100 dark:bg-emerald-950/60 text-emerald-600 dark:text-emerald-400 flex items-center justify-center mb-3 border border-emerald-200 dark:border-emerald-800">
                  <Check className="w-8 h-8 stroke-[2.5]" />
                </div>
                <h2 className="text-xl font-extrabold tracking-tight">
                  Message Ready!
                </h2>
                <p
                  className={`text-xs mt-1.5 leading-relaxed max-w-[260px] ${
                    isDarkMode ? 'text-slate-300' : 'text-[#667494]'
                  }`}
                >
                  Thanks for writing to us! You can also email us directly anytime at{' '}
                  <span className="font-bold text-[#5266fc]">{SUPPORT_EMAIL}</span>.
                </p>
                <button
                  type="button"
                  id="btn-write-us-done"
                  onClick={onClose}
                  className="w-full py-3 mt-5 rounded-full bg-[#5266fc] hover:bg-[#4357ee] text-white font-bold text-sm shadow-md active:scale-96 transition-all cursor-pointer"
                >
                  Done
                </button>
              </div>
            ) : (
              <>
                <div className="flex items-center gap-2.5 pr-8">
                  <div className="w-10 h-10 rounded-2xl bg-[#5266fc]/15 text-[#5266fc] flex items-center justify-center shrink-0">
                    <Mail className="w-5 h-5" />
                  </div>
                  <div>
                    <h2 className="text-lg font-extrabold tracking-tight leading-tight">
                      Write Us
                    </h2>
                    <p
                      className={`text-[11px] font-medium ${
                        isDarkMode ? 'text-slate-400' : 'text-[#7684a3]'
                      }`}
                    >
                      Share suggestions, bugs, or feedback
                    </p>
                  </div>
                </div>

                {/* Topic Selector Pills */}
                <div className="grid grid-cols-2 gap-1.5 mt-4">
                  {TOPICS.map((item) => {
                    const active = topic === item;
                    return (
                      <button
                        key={item}
                        type="button"
                        onClick={() => {
                          soundManager.playTap();
                          setTopic(item);
                        }}
                        className={`py-2 px-2.5 rounded-xl text-xs font-bold border transition-all cursor-pointer ${
                          active
                            ? 'bg-[#5266fc] text-white border-[#5266fc] shadow-xs'
                            : isDarkMode
                            ? 'bg-slate-800/80 text-slate-300 border-slate-700 hover:bg-slate-800'
                            : 'bg-white text-[#415075] border-[#dce4f5] hover:bg-[#f1f5fc]'
                        }`}
                      >
                        {item}
                      </button>
                    );
                  })}
                </div>

                {/* Message Box */}
                <textarea
                  id="write-us-textarea"
                  value={message}
                  onChange={(e) => setMessage(e.target.value)}
                  rows={4}
                  maxLength={500}
                  placeholder="Write your message here..."
                  className={`w-full mt-3 p-3 rounded-2xl border text-xs sm:text-sm font-medium resize-none focus:outline-hidden focus:ring-2 focus:ring-[#5266fc] transition-all select-text ${
                    isDarkMode
                      ? 'bg-slate-900/70 border-slate-700 text-white placeholder:text-slate-500'
                      : 'bg-white border-[#d9e2f4] text-[#1e2746] placeholder:text-[#96a3be]'
                  }`}
                />

                {/* Direct Support Email Row */}
                <div
                  className={`mt-2.5 px-3 py-2 rounded-xl border flex items-center justify-between text-xs ${
                    isDarkMode
                      ? 'bg-slate-800/60 border-slate-700/80 text-slate-300'
                      : 'bg-white/80 border-[#e2e9f7] text-[#4e5d80]'
                  }`}
                >
                  <span className="font-semibold truncate">{SUPPORT_EMAIL}</span>
                  <button
                    type="button"
                    id="btn-copy-support-email"
                    onClick={handleCopyEmail}
                    className="flex items-center gap-1 font-bold text-[#5266fc] hover:opacity-80 cursor-pointer shrink-0 ml-2"
                  >
                    {copied ? (
                      <>
                        <Check className="w-3.5 h-3.5 text-emerald-500" />
                        <span className="text-emerald-500">Copied</span>
                      </>
                    ) : (
                      <>
                        <Copy className="w-3.5 h-3.5" />
                        <span>Copy</span>
                      </>
                    )}
                  </button>
                </div>

                {/* Submit Button */}
                <button
                  type="button"
                  id="btn-send-write-us"
                  disabled={!message.trim()}
                  onClick={handleSend}
                  className={`w-full py-3.5 mt-4 rounded-full font-extrabold text-sm transition-all flex items-center justify-center gap-2 ${
                    message.trim()
                      ? 'bg-gradient-to-r from-[#5367fc] to-[#4357ee] hover:opacity-95 text-white shadow-md cursor-pointer active:scale-96'
                      : isDarkMode
                      ? 'bg-slate-800 text-slate-500 cursor-not-allowed'
                      : 'bg-[#e3e9f6] text-[#98a4be] cursor-not-allowed'
                  }`}
                >
                  <Send className="w-4 h-4" />
                  <span>Send Feedback</span>
                </button>
              </>
            )}
          </motion.div>
        </div>
      )}
    </AnimatePresence>
  );
};
