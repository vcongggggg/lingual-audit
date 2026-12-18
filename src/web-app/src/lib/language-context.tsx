"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useSyncExternalStore, type ReactNode } from "react";

export type Language = "vi" | "en";

type LanguageDictionary = {
  navigationLabel: string;
  navigationAriaLabel: string;
  navigationNote: string;
  languageLabel: string;
  languageName: string;
};

const LANGUAGE_STORAGE_KEY = "linguamezon-language";

const DICTIONARY: Record<Language, LanguageDictionary> = {
  vi: {
    navigationLabel: "Điều hướng chính",
    navigationAriaLabel: "Chuyển sang tiếng Anh",
    navigationNote: "Học theo nhịp độ của bạn",
    languageLabel: "Ngôn ngữ",
    languageName: "Tiếng Việt",
  },
  en: {
    navigationLabel: "Main navigation",
    navigationAriaLabel: "Switch to Vietnamese",
    navigationNote: "Learn at your own pace",
    languageLabel: "Language",
    languageName: "English",
  },
};

type LanguageContextValue = {
  language: Language;
  setLanguage: (language: Language) => void;
  toggleLanguage: () => void;
  translate: (vietnamese: string, english: string) => string;
  dictionary: LanguageDictionary;
};

const LanguageContext = createContext<LanguageContextValue | null>(null);

const languageListeners = new Set<() => void>();

function subscribeLanguage(callback: () => void) {
  languageListeners.add(callback);
  const onStorage = () => callback();
  window.addEventListener("storage", onStorage);
  return () => {
    languageListeners.delete(callback);
    window.removeEventListener("storage", onStorage);
  };
}

function getLanguageSnapshot(): Language {
  const saved = window.localStorage.getItem(LANGUAGE_STORAGE_KEY);
  return saved === "en" ? "en" : "vi";
}

export function LanguageProvider({ children }: { children: ReactNode }) {
  const language = useSyncExternalStore(
    subscribeLanguage,
    getLanguageSnapshot,
    (): Language => "vi"
  );

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);

  const setLanguage = useCallback((nextLanguage: Language) => {
    window.localStorage.setItem(LANGUAGE_STORAGE_KEY, nextLanguage);
    languageListeners.forEach((listener) => listener());
  }, []);

  const value = useMemo<LanguageContextValue>(() => ({
    language,
    setLanguage,
    toggleLanguage: () => setLanguage(getLanguageSnapshot() === "vi" ? "en" : "vi"),
    translate: (vietnamese, english) => language === "vi" ? vietnamese : english,
    dictionary: DICTIONARY[language],
  }), [language, setLanguage]);

  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>;
}

export function useLanguage() {
  const context = useContext(LanguageContext);
  if (!context) {
    throw new Error("useLanguage must be used within a LanguageProvider");
  }
  return context;
}
