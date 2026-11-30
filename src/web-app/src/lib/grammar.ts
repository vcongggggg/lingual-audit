import { fetchApi } from "@/lib/api";

export interface GrammarTopic {
  id: string; parentId: string | null; name: string; nameVi: string; slug: string;
  description: string | null; lessons: GrammarLessonSummary[];
}
export interface GrammarLessonSummary {
  id: string; title: string; titleVi: string; slug: string; description: string;
  cefrLevel: string; estimatedMinutes: number; questionCount: number;
}
export interface GrammarLocalizedText { en: string; vi: string }
export interface GrammarLocalizedList { en: string[]; vi: string[] }
export type GrammarContentText = string | GrammarLocalizedText;
export interface GrammarExample {
  englishSentence: string; vietnameseTranslation: string; grammarHighlight: string; explanation: GrammarContentText;
}
export interface GrammarTheory {
  introduction?: string; definition?: GrammarContentText; formula?: string; affirmative?: string;
  negative?: string; question?: string; usage?: GrammarContentText[]; signalWords?: string[];
  commonMistakes?: GrammarContentText[]; notes?: GrammarContentText[];
  decisionGuide?: GrammarContentText; formNotes?: GrammarContentText[]; formulaNotes?: GrammarLocalizedList;
  usageDetails?: GrammarContentText[]; lessonChecklist?: string[];
}
export interface GrammarOption { key: string; text: string }
export interface GrammarExercise { id: string; prompt: string; options: GrammarOption[]; explanation: GrammarContentText }
export interface GrammarLesson {
  id: string; topicId: string; topicName: string; topicNameVi: string; title: string; titleVi: string;
  slug: string; description: string; cefrLevel: string; estimatedMinutes: number;
  theory: GrammarTheory; examples: GrammarExample[]; exercises: GrammarExercise[];
}
export interface GrammarAnswer { questionId: string; isCorrect: boolean; correctAnswer: string; explanation: GrammarContentText }

export const grammarApi = {
  topics: (level?: string) => fetchApi<GrammarTopic[]>(`/grammar/topics${level ? `?level=${encodeURIComponent(level)}` : ""}`, { cache: "no-store" }),
  lesson: (slug: string) => fetchApi<GrammarLesson>(`/grammar/lessons/${encodeURIComponent(slug)}`, { cache: "no-store" }),
  answer: (slug: string, questionId: string, answer: string) => fetchApi<GrammarAnswer>(`/grammar/lessons/${encodeURIComponent(slug)}/answers`, {
    method: "POST", body: JSON.stringify({ questionId, answer }),
  }),
};
