"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import {
  ArrowLeft, ArrowRight, BookOpenCheck, Check, CheckCircle2, CircleHelp,
  Clock3, Lightbulb, ListChecks, RotateCcw, Sparkles, X, XCircle,
} from "lucide-react";
import { grammarApi, GrammarAnswer, GrammarLesson } from "@/lib/grammar";
import { useLanguage } from "@/lib/language-context";

type Tab = "guide" | "examples" | "quiz";
type GuideTab = "overview" | "forms" | "usage" | "tips";

export default function GrammarLessonPage() {
  const { slug } = useParams<{ slug: string }>();
  const { language, translate: t } = useLanguage();
  const vi = language === "vi";
  const contentText = (value: unknown): string => {
    if (typeof value === "string" || typeof value === "number") return String(value);
    if (value && typeof value === "object") {
      const localized = value as Partial<{ en: string; vi: string }>;
      const selected = vi ? localized.vi : localized.en;
      const fallback = vi ? localized.en : localized.vi;
      if (typeof selected === "string") return selected;
      if (typeof fallback === "string") return fallback;
    }
    return "";
  };
  const [lessonState, setLessonState] = useState<{ slug: string; lesson: GrammarLesson | null; failed: boolean }>({
    slug: "",
    lesson: null,
    failed: false,
  });
  const [tab, setTab] = useState<Tab>("guide");
  const [guideTab, setGuideTab] = useState<GuideTab>("overview");
  const [index, setIndex] = useState(0);
  const [selected, setSelected] = useState("");
  const [feedback, setFeedback] = useState<GrammarAnswer | null>(null);
  const [correctCount, setCorrectCount] = useState(0);
  const [sending, setSending] = useState(false);
  const [checkError, setCheckError] = useState(false);

  const loading = lessonState.slug !== slug;
  const lesson = loading ? null : lessonState.lesson;
  const loadFailed = !loading && lessonState.failed;

  const resetQuiz = () => { setIndex(0); setSelected(""); setFeedback(null); setCorrectCount(0); setCheckError(false); };

  useEffect(() => {
    let alive = true;
    grammarApi.lesson(slug)
      .then((value) => {
        if (!alive) return;
        setLessonState({ slug, lesson: value, failed: false });
        setTab("guide");
        setGuideTab("overview");
        setIndex(0);
        setSelected("");
        setFeedback(null);
        setCorrectCount(0);
        setCheckError(false);
      })
      .catch(() => {
        if (alive) setLessonState({ slug, lesson: null, failed: true });
      });
    return () => { alive = false; };
  }, [slug]);

  const checkAnswer = async () => {
    const question = lesson?.exercises[index];
    if (!lesson || !question || !selected || sending) return;
    setSending(true);
    setCheckError(false);
    try {
      const result = await grammarApi.answer(lesson.slug, question.id, selected);
      setFeedback(result);
      if (result.isCorrect) setCorrectCount((score) => score + 1);
    } catch {
      setCheckError(true);
    } finally {
      setSending(false);
    }
  };

  const nextQuestion = () => { setIndex((value) => value + 1); setSelected(""); setFeedback(null); setCheckError(false); };

  if (loading) return <main className="mx-auto max-w-5xl px-4 py-16 text-center text-[#707568]">{t("Đang tải bài học…", "Loading lesson…")}</main>;
  if (!lesson) return <main className="mx-auto max-w-5xl px-4 py-12"><Link href="/grammar" className="inline-flex items-center gap-2 text-sm font-bold text-[#536347]"><ArrowLeft size={16} />{t("Về lộ trình Grammar", "Back to Grammar")}</Link><p className="mt-8 rounded-2xl bg-white p-6">{loadFailed ? t("Không tải được bài học. Hãy thử tải lại.", "Could not load this lesson. Please try again.") : t("Không tìm thấy bài học.", "Lesson not found.")}</p></main>;

  const theory = lesson.theory;
  const formulaNotes = theory.formulaNotes
    ? (vi ? theory.formulaNotes.vi : theory.formulaNotes.en)
    : (theory.formNotes ?? []).map(contentText);
  const question = lesson.exercises[index];
  const completionPercent = lesson.exercises.length ? Math.round((index / lesson.exercises.length) * 100) : 0;
  const tabs: Array<{ id: Tab; label: string; icon: React.ReactNode }> = [
    { id: "guide", label: t("Hướng dẫn chi tiết", "Full guide"), icon: <BookOpenCheck size={16} /> },
    { id: "examples", label: t("Ví dụ phân tích", "Worked examples"), icon: <Sparkles size={16} /> },
    { id: "quiz", label: t("Luyện tập", "Practice quiz"), icon: <CircleHelp size={16} /> },
  ];
  const guideTabs: Array<{ id: GuideTab; label: string }> = [
    { id: "overview", label: t("Tổng quan", "Overview") },
    { id: "forms", label: t("Cấu trúc", "Forms") },
    ...((theory.decisionGuide || theory.usageDetails?.length || theory.signalWords?.length) ? [{ id: "usage" as const, label: t("Cách dùng", "Usage") }] : []),
    ...((theory.commonMistakes?.length || theory.notes?.length || theory.lessonChecklist?.length) ? [{ id: "tips" as const, label: t("Lỗi & ghi nhớ", "Tips") }] : []),
  ];
  const activeGuideTab = guideTabs.some((item) => item.id === guideTab) ? guideTab : guideTabs[0].id;
  const idFor = (label: string) => label.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/(^-|-$)/g, "");
  const section = (title: string, value?: string, subtitle?: string) => value ? (
    <section id={idFor(title)} className="scroll-mt-28 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7">
      <div className="flex items-start gap-3"><span className="mt-0.5 inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-xl bg-[#f0f2e8] text-[#66744f]"><Check size={16} /></span><div><h2 className="text-lg font-extrabold text-[#29382e]">{title}</h2>{subtitle && <p className="mt-1 text-sm leading-6 text-[#7a7e73]">{subtitle}</p>}</div></div>
      <p className="mt-4 whitespace-pre-line text-sm leading-7 text-[#344238]">{contentText(value)}</p>
    </section>
  ) : null;

  return <main className="mx-auto min-h-screen max-w-6xl px-4 pb-24 pt-6 sm:px-6 lg:px-8">
    <Link href="/grammar" className="inline-flex items-center gap-2 text-sm font-bold text-[#667153] transition hover:text-[#26392f]"><ArrowLeft size={16} />{t("Lộ trình Grammar", "Grammar learning path")}</Link>

    <header className="relative mt-5 overflow-hidden rounded-[2rem] bg-[#26392f] p-6 text-white sm:p-9">
      <div className="pointer-events-none absolute -right-16 -top-24 h-72 w-72 rounded-full bg-[#d6e39e]/10 blur-2xl" />
      <div className="relative">
        <div className="flex flex-wrap items-center gap-2 text-xs font-bold uppercase tracking-wider text-[#d6e39e]"><span>{contentText(vi ? lesson.topicNameVi : lesson.topicName)}</span><span className="text-white/40">/</span><span>{contentText(lesson.cefrLevel)}</span></div>
        <h1 className="mt-3 text-3xl font-black tracking-tight sm:text-4xl">{contentText(vi ? lesson.titleVi : lesson.title)}</h1>
        <p className="mt-3 max-w-3xl leading-7 text-white/80">{contentText(lesson.description)}</p>
        <div className="mt-6 flex flex-wrap gap-3 text-xs font-semibold text-white/75">
          <span className="inline-flex items-center gap-1.5 rounded-full bg-white/10 px-3 py-2"><Clock3 size={14} />{lesson.estimatedMinutes} {t("phút học", "min lesson")}</span>
          <span className="inline-flex items-center gap-1.5 rounded-full bg-white/10 px-3 py-2"><CircleHelp size={14} />{lesson.exercises.length} {t("câu luyện tập", "practice questions")}</span>
          <span className="inline-flex items-center gap-1.5 rounded-full bg-white/10 px-3 py-2"><ListChecks size={14} />{(theory.usage ?? []).length} {t("mục tiêu sử dụng", "usage goals")}</span>
        </div>
      </div>
    </header>

    <nav className="sticky top-2 z-20 mt-5 flex gap-2 overflow-x-auto rounded-2xl border border-[#e6e9df] bg-[#f8f8f4]/95 p-2 shadow-sm backdrop-blur" aria-label={t("Phần bài học", "Lesson sections")}>
      {tabs.map((item) => <button key={item.id} onClick={() => setTab(item.id)} className={`inline-flex shrink-0 items-center gap-2 rounded-xl px-4 py-3 text-sm font-bold transition ${tab === item.id ? "bg-[#26392f] text-white shadow-sm" : "text-[#59614e] hover:bg-white"}`}>{item.icon}{item.label}</button>)}
    </nav>

    {tab === "guide" && <div className="mt-5">
      <nav className="mb-4 flex gap-2 overflow-x-auto pb-1" aria-label={t("Danh mục hướng dẫn", "Guide categories")}>
        {guideTabs.map((item) => <button key={item.id} onClick={() => setGuideTab(item.id)} aria-pressed={activeGuideTab === item.id} className={`shrink-0 rounded-full border px-4 py-2.5 text-sm font-bold transition ${activeGuideTab === item.id ? "border-[#879568] bg-[#edf1e2] text-[#3e4c36]" : "border-[#e6e9df] bg-white text-[#697264] hover:border-[#bbc69e]"}`}>{item.label}</button>)}
      </nav>
      <div className="space-y-4">
        {activeGuideTab === "overview" && <>
        <section className="rounded-3xl border border-[#dfe6cd] bg-[#f3f5ec] p-5 sm:p-7">
          <div className="flex items-center gap-2 text-sm font-extrabold text-[#49583b]"><Sparkles size={17} />{t("Mục tiêu bài học", "What you will learn")}</div>
          <p className="mt-2 text-sm leading-7 text-[#465044]">{contentText(theory.definition || theory.introduction || lesson.description)}</p>
          {(theory.usage?.length ?? 0) > 0 && <ul className="mt-4 grid gap-2 sm:grid-cols-2">{theory.usage!.map((item, i) => <li key={i} className="flex gap-2 rounded-xl bg-white/80 p-3 text-sm leading-6 text-[#465044]"><CheckCircle2 size={16} className="mt-1 shrink-0 text-[#75855b]" />{contentText(item)}</li>)}</ul>}
        </section>
        </>}

        {activeGuideTab === "forms" && <>
        {section(t("Cấu trúc và công thức", "Form and structure"), contentText(theory.formula), t("Đọc công thức cùng ví dụ bên dưới; xác định chủ ngữ, trợ động từ và dạng động từ trước khi tự đặt câu.", "Read the pattern with the worked examples below. Identify the subject, auxiliary, and verb form before building your own sentence."))}
        {formulaNotes.length ? <section id="form-notes" className="scroll-mt-28 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7"><h2 className="text-lg font-extrabold text-[#29382e]">{t("Ghi chú công thức", "Form notes")}</h2><ol className="mt-4 space-y-3">{formulaNotes.map((note, i) => <li key={i} className="flex gap-3 rounded-2xl bg-[#f7f8f4] p-4 text-sm leading-7 text-[#465044]"><span className="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[#e8eddb] text-xs font-black text-[#66734f]">{i + 1}</span>{note}</li>)}</ol></section> : null}
        <section id={idFor(t("Ba dạng câu", "Three sentence forms"))} className="scroll-mt-28 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7">
          <h2 className="text-lg font-extrabold text-[#29382e]">{t("Ba dạng câu", "Three sentence forms")}</h2>
          <p className="mt-1 text-sm leading-6 text-[#7a7e73]">{t("So sánh cách giữ nguyên thì khi đổi từ khẳng định sang phủ định và câu hỏi.", "Compare how the tense stays consistent as you change an affirmative into a negative or question.")}</p>
          <div className="mt-4 grid gap-3 md:grid-cols-3">
            {[
              { title: t("Khẳng định", "Affirmative"), text: contentText(theory.affirmative), tone: "bg-[#f1f4e9] text-[#344238]" },
              { title: t("Phủ định", "Negative"), text: contentText(theory.negative), tone: "bg-[#fff7e9] text-[#55452c]" },
              { title: t("Câu hỏi", "Question"), text: contentText(theory.question), tone: "bg-[#eef4f5] text-[#33464a]" },
            ].map((form) => <article key={form.title} className={`min-h-32 rounded-2xl p-4 ${form.tone}`}><h3 className="text-xs font-extrabold uppercase tracking-wide opacity-70">{form.title}</h3><p className="mt-3 whitespace-pre-line text-sm font-semibold leading-6">{form.text || t("Xem công thức tổng quát ở trên.", "See the general form above.")}</p></article>)}
          </div>
        </section>
        </>}

        {activeGuideTab === "usage" && <>
        {theory.decisionGuide && <section id="choosing-the-right-form" className="scroll-mt-28 rounded-3xl border border-[#d9e3c6] bg-[#f4f6ee] p-5 shadow-sm sm:p-7"><h2 className="flex items-center gap-2 text-lg font-extrabold text-[#29382e]"><Lightbulb size={18} className="text-[#78885c]" />{t("Chọn cấu trúc đúng", "Choosing the right form")}</h2><p className="mt-3 whitespace-pre-line text-sm leading-7 text-[#465044]">{contentText(theory.decisionGuide)}</p></section>}
        {theory.usageDetails?.length ? <section id="when-to-use-it" className="scroll-mt-28 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7"><h2 className="text-lg font-extrabold text-[#29382e]">{t("Khi nào dùng", "When to use it")}</h2><div className="mt-4 grid gap-3 sm:grid-cols-2">{theory.usageDetails.map((detail, i) => <article key={i} className="rounded-2xl border border-[#edf0e7] p-4"><span className="text-xs font-extrabold uppercase tracking-wide text-[#7c8961]">{t("Tình huống", "Use case")} {i + 1}</span><p className="mt-2 text-sm leading-7 text-[#465044]">{contentText(detail)}</p></article>)}</div></section> : null}
        {theory.signalWords?.length ? <section id={idFor(t("Dấu hiệu nhận biết", "Signal words"))} className="scroll-mt-28 rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7"><h2 className="text-lg font-extrabold text-[#29382e]">{t("Dấu hiệu nhận biết", "Signal words")}</h2><p className="mt-1 text-sm leading-6 text-[#7a7e73]">{t("Đây là gợi ý để đọc ngữ cảnh, không phải quy tắc chọn thì tự động. Hãy xem cả mốc thời gian và ý nghĩa câu.", "These words are clues, not automatic tense rules. Check the time reference and intended meaning too.")}</p><div className="mt-4 flex flex-wrap gap-2">{theory.signalWords.map((word, i) => <span key={i} className="rounded-full bg-[#f0f2e8] px-3 py-2 text-xs font-bold text-[#596347]">{contentText(word)}</span>)}</div></section> : null}
        </>}

        {activeGuideTab === "tips" && <>
        {theory.commonMistakes?.length ? <section id={idFor(t("Lỗi thường gặp", "Common mistakes"))} className="scroll-mt-28 rounded-3xl border border-amber-200 bg-amber-50 p-5 shadow-sm sm:p-7"><h2 className="flex items-center gap-2 text-lg font-extrabold text-amber-950"><XCircle size={18} />{t("Lỗi thường gặp và cách tránh", "Common mistakes and how to avoid them")}</h2><ul className="mt-4 space-y-3">{theory.commonMistakes.map((item, i) => <li key={i} className="flex gap-3 rounded-2xl bg-white/70 p-4 text-sm leading-7 text-amber-950"><span className="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-amber-100 text-xs font-black">{i + 1}</span>{contentText(item)}</li>)}</ul></section> : null}

        {theory.notes?.length ? <section className="rounded-3xl border border-[#e6e9df] bg-white p-5 shadow-sm sm:p-7"><h2 className="flex items-center gap-2 text-lg font-extrabold text-[#29382e]"><Lightbulb size={18} className="text-[#89976b]" />{t("Mẹo ghi nhớ", "Key reminders")}</h2><ul className="mt-3 space-y-2">{theory.notes.map((note, i) => <li key={i} className="flex gap-2 text-sm leading-7 text-[#465044]"><span className="font-black text-[#849268]">•</span>{contentText(note)}</li>)}</ul></section> : null}
        {theory.lessonChecklist?.length ? <section id="lesson-checklist" className="scroll-mt-28 rounded-3xl border border-[#dfe6cd] bg-[#f3f5ec] p-5 shadow-sm sm:p-7"><h2 className="flex items-center gap-2 text-lg font-extrabold text-[#29382e]"><ListChecks size={18} />{t("T\u1EF1 ki\u1EC3m tra", "Before you finish")}</h2><ul className="mt-4 grid gap-2 sm:grid-cols-3">{theory.lessonChecklist.map((item, i) => <li key={i} className="flex gap-2 rounded-xl bg-white/80 p-3 text-sm leading-6 text-[#465044]"><CheckCircle2 size={16} className="mt-1 shrink-0 text-[#75855b]" />{item}</li>)}</ul></section> : null}
        </>}
      </div>
    </div>}

    {tab === "examples" && <div className="mt-5 space-y-4">{lesson.examples.length === 0 ? <p className="rounded-3xl bg-white p-8 text-center text-sm text-[#707568]">{t("Ví dụ đang được cập nhật.", "Examples are being prepared.")}</p> : lesson.examples.map((example, i) => <article key={i} className="overflow-hidden rounded-3xl border border-[#e6e9df] bg-white shadow-sm"><div className="flex items-center justify-between border-b border-[#eef0e9] bg-[#fafbf8] px-5 py-3"><span className="text-xs font-extrabold uppercase tracking-wider text-[#78835e]">{t("Ví dụ", "Example")} {String(i + 1).padStart(2, "0")}</span><span className="rounded-full bg-[#eef2e4] px-3 py-1 text-[11px] font-bold text-[#66734f]">{lesson.cefrLevel}</span></div><div className="p-5 sm:p-7"><p className="text-xl font-bold leading-8 text-[#29382e]">{example.englishSentence}</p><p className="mt-2 text-sm text-[#71786c]">{example.vietnameseTranslation}</p><div className="mt-5 grid gap-3 sm:grid-cols-[180px_1fr]"><div className="rounded-2xl bg-[#eff2e6] p-4"><p className="text-[10px] font-extrabold uppercase tracking-wider text-[#75805b]">{t("Điểm ngữ pháp", "Grammar focus")}</p><p className="mt-2 font-extrabold text-[#45543a]">{example.grammarHighlight}</p></div><div className="rounded-2xl bg-[#f7f8f4] p-4"><p className="text-[10px] font-extrabold uppercase tracking-wider text-[#75805b]">{t("Vì sao dùng cấu trúc này?", "Why this form?")}</p><p className="mt-2 text-sm leading-7 text-[#465044]">{contentText(example.explanation)}</p></div></div></div></article>)}<button onClick={() => setTab("quiz")} className="inline-flex items-center gap-2 rounded-xl bg-[#26392f] px-5 py-3 text-sm font-bold text-white">{t("Đã hiểu, làm quiz", "Got it, start the quiz")}<ArrowRight size={16} /></button></div>}

    {tab === "quiz" && <section className="mt-5 rounded-3xl border border-[#e4e8db] bg-white p-5 shadow-sm sm:p-8">
      {lesson.exercises.length === 0 ? <div className="py-8 text-center"><CircleHelp size={34} className="mx-auto text-[#89976b]" /><p className="mt-3 text-sm text-[#707568]">{t("Bài quiz đang được cập nhật.", "Quiz questions are being prepared.")}</p></div> : !question ? <div className="py-8 text-center"><CheckCircle2 className="mx-auto text-emerald-600" size={44} /><p className="mt-4 text-xs font-extrabold uppercase tracking-wider text-[#7d8861]">{t("Kết quả của bạn", "Your result")}</p><h2 className="mt-2 text-3xl font-black text-[#26392f]">{correctCount} / {lesson.exercises.length}</h2><p className="mt-2 text-sm text-[#707568]">{t("Hãy xem lại ví dụ và thử lại nếu bạn muốn củng cố kiến thức.", "Review the examples and try again if you want to strengthen your understanding.")}</p><button onClick={resetQuiz} className="mt-6 inline-flex items-center gap-2 rounded-xl bg-[#26392f] px-5 py-3 text-sm font-bold text-white"><RotateCcw size={16} />{t("Làm lại bài quiz", "Retry the quiz")}</button></div> : <>
        <div className="flex items-center justify-between gap-3"><div><p className="text-xs font-extrabold uppercase tracking-wider text-[#7c8660]">{t("Luyện tập có phản hồi", "Practice with feedback")}</p><p className="mt-1 text-sm text-[#747a6d]">{t("Chọn đáp án, sau đó đọc giải thích trước khi sang câu tiếp theo.", "Choose an answer, then read the explanation before moving on.")}</p></div><span className="rounded-full bg-[#f0f2e8] px-3 py-1.5 text-xs font-extrabold text-[#596347]">{correctCount} {t("đúng", "correct")}</span></div>
        <div className="mt-6 flex items-center justify-between text-xs font-bold text-[#72796b]"><span>{t("Câu", "Question")} {index + 1} / {lesson.exercises.length}</span><span>{lesson.cefrLevel}</span></div><div className="mt-2 h-2 overflow-hidden rounded-full bg-[#e9ecdf]"><div className="h-full rounded-full bg-[#879568] transition-all" style={{ width: `${Math.max(completionPercent, 12)}%` }} /></div>
        <h2 className="mt-7 text-xl font-extrabold leading-8 text-[#2c3a30] sm:text-2xl">{question.prompt}</h2>
        <div className="mt-5 grid gap-3 sm:grid-cols-2">{question.options.map((option) => <button key={option.key} disabled={!!feedback} onClick={() => setSelected(option.key)} className={`flex items-start gap-3 rounded-2xl border p-4 text-left text-sm font-semibold leading-6 transition ${feedback && feedback.correctKey === option.key ? "border-emerald-300 bg-emerald-50 text-emerald-950" : feedback && selected === option.key ? "border-rose-200 bg-rose-50 text-rose-950" : selected === option.key ? "border-[#78865e] bg-[#f1f4e8] text-[#334131]" : "border-[#e5e9df] text-[#475145] hover:border-[#b8c49a] hover:bg-[#f8f9f4]"}`}><span className="inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-[#edf0e5] text-xs font-extrabold text-[#697650]">{feedback && feedback.correctKey === option.key ? <Check size={15} /> : feedback && selected === option.key ? <X size={15} /> : option.key}</span><span>{option.text}</span></button>)}</div>
        {feedback && <div role="status" className={`mt-5 rounded-2xl p-4 ${feedback.isCorrect ? "bg-emerald-50 text-emerald-950" : "bg-amber-50 text-amber-950"}`}><p className="flex items-center gap-2 font-extrabold">{feedback.isCorrect ? <CheckCircle2 size={18} /> : <XCircle size={18} />}{feedback.isCorrect ? t("Chính xác!", "Correct!") : `${t("Đáp án đúng", "Correct answer")}: ${feedback.correctAnswer}`}</p><p className="mt-2 text-sm leading-7">{contentText(feedback.explanation)}</p></div>}
        {checkError && <p role="alert" className="mt-4 text-sm text-rose-800">{t("Chưa kiểm tra được câu trả lời. Hãy thử lại.", "Could not check that answer. Please try again.")}</p>}
        <div className="mt-6 flex justify-end">{feedback ? <button onClick={nextQuestion} className="inline-flex items-center gap-2 rounded-xl bg-[#26392f] px-5 py-3 text-sm font-bold text-white">{t("Câu tiếp theo", "Next question")}<ArrowRight size={16} /></button> : <button onClick={checkAnswer} disabled={!selected || sending} className="rounded-xl bg-[#26392f] px-5 py-3 text-sm font-bold text-white disabled:opacity-40">{sending ? t("Đang kiểm tra…", "Checking…") : t("Kiểm tra đáp án", "Check answer")}</button>}</div>
      </>}
    </section>}
  </main>;
}
