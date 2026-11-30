"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { ArrowRight, BookOpen, Clock3, Search } from "lucide-react";
import { grammarApi, GrammarTopic } from "@/lib/grammar";
import { useLanguage } from "@/lib/language-context";

const LEVELS = ["All", "A1", "A2", "B1", "B2", "C1"];

export default function GrammarLearningPage() {
  const { language, translate: t } = useLanguage();
  const vi = language === "vi";
  const [level, setLevel] = useState("All");
  const [activeRootSlug, setActiveRootSlug] = useState("tenses");
  const [activeSubtopicSlug, setActiveSubtopicSlug] = useState("");
  const [query, setQuery] = useState("");
  const [fetchState, setFetchState] = useState<{ key: string; topics: GrammarTopic[]; failed: boolean }>({
    key: "",
    topics: [],
    failed: false,
  });

  const loading = fetchState.key !== level;
  const topics = useMemo(() => (loading ? [] : fetchState.topics), [loading, fetchState.topics]);
  const loadFailed = !loading && fetchState.failed;

  useEffect(() => {
    let alive = true;
    grammarApi.topics(level === "All" ? undefined : level)
      .then((data) => { if (alive) setFetchState({ key: level, topics: data, failed: false }); })
      .catch(() => { if (alive) setFetchState({ key: level, topics: [], failed: true }); });
    return () => { alive = false; };
  }, [level]);

  const children = useMemo(() => {
    const map = new Map<string, GrammarTopic[]>();
    for (const topic of topics) if (topic.parentId) map.set(topic.parentId, [...(map.get(topic.parentId) ?? []), topic]);
    return map;
  }, [topics]);
  const search = query.trim().toLocaleLowerCase();
  const lessonMatches = (lesson: GrammarTopic["lessons"][number]) => !search || `${lesson.title} ${lesson.titleVi} ${lesson.description}`.toLocaleLowerCase().includes(search);
  const hasMatch = (topic: GrammarTopic): boolean => (!search || `${topic.name} ${topic.nameVi} ${topic.description ?? ""}`.toLocaleLowerCase().includes(search))
    || topic.lessons.some(lessonMatches) || (children.get(topic.id) ?? []).some(hasMatch);
  const lessonTotal = (topic: GrammarTopic): number => topic.lessons.filter(lessonMatches).length + (children.get(topic.id) ?? []).reduce((n, child) => n + lessonTotal(child), 0);

  const renderTopic = (topic: GrammarTopic, depth = 0): React.ReactNode => {
    const subtopics = (children.get(topic.id) ?? []).filter(hasMatch);
    const lessons = topic.lessons.filter(lessonMatches);
    if (!hasMatch(topic)) return null;
    return <div key={topic.id} className={depth ? "mt-5 border-l-2 border-[#edf0e5] pl-4 sm:pl-5" : "mt-6"}>
      {depth > 0 && <div className="mb-3 flex items-center justify-between gap-3"><h4 className="font-bold text-[#59614e]">{vi ? topic.nameVi : topic.name}</h4><span className="text-xs text-[#858a7d]">{lessonTotal(topic)} {t("bài", "lessons")}</span></div>}
      {lessons.length > 0 && <div className="grid gap-3 md:grid-cols-2">{lessons.map((lesson) => <Link key={lesson.id} href={`/grammar/${lesson.slug}`} className="group flex min-h-24 items-center gap-4 rounded-2xl border border-[#e8ebdf] p-4 transition hover:-translate-y-0.5 hover:border-[#aeb98c] hover:shadow-md">
        <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[#eff2e5] text-[#65734f]"><BookOpen size={20} /></div>
        <div className="min-w-0 flex-1"><div className="flex flex-wrap items-center gap-2"><h5 className="font-bold text-[#29382e]">{vi ? lesson.titleVi : lesson.title}</h5><span className="rounded-md bg-[#f4f5ef] px-1.5 py-0.5 text-[10px] font-bold text-[#69734f]">{lesson.cefrLevel}</span></div><p className="mt-1 line-clamp-2 text-xs text-[#7a7e73]">{lesson.description}</p><div className="mt-2 flex items-center gap-3 text-[11px] text-[#82867c]"><span className="inline-flex items-center gap-1"><Clock3 size={12} />{lesson.estimatedMinutes} {t("phút", "min")}</span><span>{lesson.questionCount} {t("câu luyện tập", "quiz questions")}</span></div></div><ArrowRight size={17} className="shrink-0 text-[#a3a995] transition group-hover:translate-x-1 group-hover:text-[#526345]" />
      </Link>)}</div>}
      {subtopics.map((child) => renderTopic(child, depth + 1))}
    </div>;
  };
  const roots = topics.filter((topic) => !topic.parentId && hasMatch(topic));
  const activeRoot = roots.find((topic) => topic.slug === activeRootSlug) ?? roots[0];
  const subtopics = activeRoot ? (children.get(activeRoot.id) ?? []).filter(hasMatch) : [];
  const activeTopic = activeSubtopicSlug ? (subtopics.find((topic) => topic.slug === activeSubtopicSlug) ?? subtopics[0] ?? activeRoot) : activeRoot;
  const showingOverview = Boolean(activeRoot && !activeSubtopicSlug && subtopics.length);
  const selectRoot = (topic: GrammarTopic) => {
    setActiveRootSlug(topic.slug);
    setActiveSubtopicSlug("");
  };

  return <main className="mx-auto min-h-screen max-w-6xl px-4 pb-20 pt-8 sm:px-6 lg:px-8">
    <header data-tour="grammar-header" className="flex flex-col gap-5 sm:flex-row sm:items-end sm:justify-between"><div><p className="text-xs font-bold uppercase tracking-[.18em] text-[#8a916f]">LINGUAL · {t("LỘ TRÌNH NGỮ PHÁP", "GRAMMAR LEARNING PATH")}</p><h1 className="mt-1 text-3xl font-black tracking-tight text-[#26392f] sm:text-4xl">{t("Học ngữ pháp tiếng Anh", "English Grammar")}</h1><p className="mt-2 max-w-2xl text-sm leading-6 text-[#72786c]">{t("Chọn một chủ điểm để học hướng dẫn, xem ví dụ và làm quiz. Bắt đầu với các thì tiếng Anh.", "Choose a topic to study its guide, examples, and quiz. Start with English tenses.")}</p></div><div className="flex flex-wrap gap-2">{LEVELS.map((item) => <button key={item} onClick={() => setLevel(item)} className={`rounded-full px-3.5 py-2 text-xs font-bold transition ${level === item ? "bg-[#26392f] text-white" : "bg-white text-[#59614e] ring-1 ring-[#e0e5d6] hover:bg-[#f3f5ec]"}`}>{item === "All" ? t("Tất cả", "All") : item}</button>)}</div></header>
    <label className="mt-6 flex items-center gap-3 rounded-2xl border border-[#e1e5d9] bg-white px-4 py-3 text-[#858a7d] focus-within:border-[#89976b]"><Search size={18} /><span className="sr-only">{t("Tìm chủ điểm", "Search topics")}</span><input value={query} onChange={(e) => setQuery(e.target.value)} className="w-full bg-transparent text-sm text-[#334237] outline-none" placeholder={t("Tìm thì, cấu trúc hoặc chủ điểm…", "Search tenses, structures, or topics…")} /></label>
    {!loading && !loadFailed && roots.length > 0 && <>
      <nav className="sticky top-2 z-20 mt-5 -mx-1 flex gap-2 overflow-x-auto rounded-2xl border border-[#e6e9df] bg-[#f8f8f4]/95 p-2 shadow-sm backdrop-blur" aria-label={t("Danh m\u1ee5c ng\u1eef ph\u00e1p", "Grammar categories")}>
        {roots.map((topic) => <button key={topic.id} onClick={() => selectRoot(topic)} aria-current={activeRoot?.id === topic.id ? "page" : undefined} className={`flex shrink-0 items-center gap-2 rounded-xl px-4 py-3 text-sm font-bold transition ${activeRoot?.id === topic.id ? "bg-[#26392f] text-white shadow-sm" : "text-[#59614e] hover:bg-white"}`}><span>{vi ? topic.nameVi : topic.name}</span><span className={`rounded-full px-2 py-0.5 text-[10px] ${activeRoot?.id === topic.id ? "bg-white/15 text-white" : "bg-[#eef0e7] text-[#69734f]"}`}>{lessonTotal(topic)}</span></button>)}
      </nav>
      {subtopics.length > 0 && <nav className="mt-3 flex gap-2 overflow-x-auto pb-1" aria-label={t("Ch\u1ee7 \u0111i\u1ec3m con", "Subtopics")}>
        <button onClick={() => setActiveSubtopicSlug("")} aria-pressed={!activeSubtopicSlug} className={`shrink-0 rounded-full border px-3.5 py-2 text-xs font-semibold transition ${!activeSubtopicSlug ? "border-[#879568] bg-[#edf1e2] text-[#3e4c36]" : "border-[#e6e9df] bg-white text-[#697264] hover:border-[#bbc69e]"}`}>{t("T\u1ea5t c\u1ea3 nh\u00f3m", "Overview")}</button>
        {subtopics.map((topic) => <button key={topic.id} onClick={() => setActiveSubtopicSlug(topic.slug)} aria-pressed={activeSubtopicSlug === topic.slug} className={`shrink-0 rounded-full border px-3.5 py-2 text-xs font-semibold transition ${activeSubtopicSlug === topic.slug ? "border-[#879568] bg-[#edf1e2] text-[#3e4c36]" : "border-[#e6e9df] bg-white text-[#697264] hover:border-[#bbc69e]"}`}>{vi ? topic.nameVi : topic.name}<span className="ml-2 text-[10px] opacity-65">{lessonTotal(topic)}</span></button>)}
      </nav>}
    </>}
    {loading && <p className="mt-6 rounded-3xl bg-white p-8 text-center text-sm text-[#707568]">{t("Đang tải chương trình học…", "Loading the curriculum…")}</p>}
    {!loading && loadFailed && <p role="alert" className="mt-6 rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900">{t("Chưa tải được nội dung ngữ pháp. Hãy kiểm tra backend và migration.", "Grammar lessons could not be loaded. Check the backend and database migration.")}</p>}
    {!loading && !loadFailed && roots.length === 0 && <p className="mt-6 rounded-3xl bg-white p-8 text-center text-sm text-[#707568]">{t("Chưa có bài phù hợp với bộ lọc này.", "No lessons match these filters yet.")}</p>}
    {!loading && !loadFailed && activeRoot && activeTopic && <section className="mt-5 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7"><div className="flex items-start justify-between gap-4"><div><p className="text-xs font-bold uppercase tracking-wider text-[#89936f]">{vi ? activeRoot.nameVi : activeRoot.name}</p><h2 className="mt-1 text-2xl font-extrabold text-[#26392f]">{showingOverview ? (vi ? activeRoot.nameVi : activeRoot.name) : (vi ? activeTopic.nameVi : activeTopic.name)}</h2><p className="mt-1 max-w-2xl text-sm leading-6 text-[#72786c]">{showingOverview ? activeRoot.description : (activeTopic.description ?? activeRoot.description)}</p></div><span className="shrink-0 rounded-full bg-[#f0f2e8] px-3 py-1.5 text-xs font-bold text-[#586347]">{lessonTotal(showingOverview ? activeRoot : activeTopic)} {t("b\u00e0i", "lessons")}</span></div>{showingOverview ? <div className="mt-6 space-y-5">
      {activeRoot.lessons.filter(lessonMatches).length > 0 && <div className="grid gap-3 sm:grid-cols-2">{activeRoot.lessons.filter(lessonMatches).map((lesson) => <Link key={lesson.id} href={`/grammar/${lesson.slug}`} className="group flex min-h-24 items-center gap-4 rounded-2xl border border-[#e8ebdf] p-4 transition hover:-translate-y-0.5 hover:border-[#aeb98c] hover:shadow-md"><span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[#eff2e5] text-[#65734f]"><BookOpen size={20} /></span><span className="min-w-0 flex-1"><span className="flex flex-wrap items-center gap-2 font-bold text-[#29382e]">{vi ? lesson.titleVi : lesson.title}<span className="rounded-md bg-[#f4f5ef] px-1.5 py-0.5 text-[10px] font-bold text-[#69734f]">{lesson.cefrLevel}</span></span><span className="mt-1 block line-clamp-2 text-xs text-[#7a7e73]">{lesson.description}</span><span className="mt-2 block text-[11px] text-[#82867c]">{lesson.questionCount} {t("câu luyện tập", "quiz questions")}</span></span><ArrowRight size={17} className="shrink-0 text-[#a3a995] transition group-hover:translate-x-1 group-hover:text-[#526345]" /></Link>)}</div>}
      <div className="grid gap-3 sm:grid-cols-2">{subtopics.map((topic) => <button key={topic.id} onClick={() => setActiveSubtopicSlug(topic.slug)} className="group flex min-h-24 items-center gap-4 rounded-2xl border border-[#e8ebdf] p-4 text-left transition hover:-translate-y-0.5 hover:border-[#aeb98c] hover:shadow-md"><span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[#eff2e5] text-[#65734f]"><BookOpen size={20} /></span><span className="min-w-0 flex-1"><span className="block font-bold text-[#29382e]">{vi ? topic.nameVi : topic.name}</span><span className="mt-1 block line-clamp-2 text-xs text-[#7a7e73]">{topic.description}</span><span className="mt-2 block text-[11px] text-[#82867c]">{lessonTotal(topic)} {t("b\u00e0i", "lessons")}</span></span><ArrowRight size={17} className="shrink-0 text-[#a3a995] transition group-hover:translate-x-1 group-hover:text-[#526345]" /></button>)}</div>
    </div> : renderTopic(activeTopic)}</section>}
  </main>;
}
