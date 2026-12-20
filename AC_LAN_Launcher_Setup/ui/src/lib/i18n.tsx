import React, { createContext, useContext } from "react"

interface I18nContextValue {
  lang: string
  dict: Record<string, string>
  t: (key: string, fallback?: string) => string
  tf: (key: string, ...args: Array<string | number>) => string
}

const I18nContext = createContext<I18nContextValue>({
  lang: "en",
  dict: {},
  t: (k, fb) => fb ?? k,
  tf: (k) => k,
})

export function I18nProvider({
  lang,
  dict,
  children,
}: {
  lang: string
  dict: Record<string, string>
  children: React.ReactNode
}) {
  const t = (key: string, fallback?: string): string => {
    const val = dict[key]
    if (typeof val === "string" && val.length > 0) return val
    return fallback ?? key
  }

  const tf = (key: string, ...args: Array<string | number>): string => {
    let text = t(key)
    args.forEach((arg, idx) => {
      text = text.split(`{${idx}}`).join(String(arg))
    })
    return text
  }

  return (
    <I18nContext.Provider value={{ lang, dict, t, tf }}>
      {children}
    </I18nContext.Provider>
  )
}

export function useI18n() {
  return useContext(I18nContext)
}
