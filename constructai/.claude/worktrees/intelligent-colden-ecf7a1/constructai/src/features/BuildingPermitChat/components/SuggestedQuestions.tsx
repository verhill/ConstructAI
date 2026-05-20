interface SuggestedQuestionsProps {
  onSelect: (question: string) => void;
}

const SUGGESTED_QUESTIONS = [
  'Får jag bygga en altan utan bygglov?',
  'Hur lång tid har kommunen på sig att handlägga bygglov?',
  'När krävs anmälan istället för bygglov?',
  'Vad är ett attefallshus och vad gäller för det?',
];

export function SuggestedQuestions({ onSelect }: SuggestedQuestionsProps) {
  return (
    <div className="p-2">
      <p className="mb-4 text-[13px] leading-relaxed text-[#6B7280]">
        Hej! Jag kan hjälpa dig med frågor om bygglov och plan- och bygglagen (PBL). Här är några
        exempel:
      </p>
      <p className="mb-2 text-[11px] font-semibold uppercase tracking-wide text-[#9CA3AF]">
        Förslag på frågor
      </p>
      <div className="flex flex-col gap-2">
        {SUGGESTED_QUESTIONS.map(question => (
          <button
            key={question}
            onClick={() => onSelect(question)}
            className="rounded-xl border border-[#E5E7EB] px-3.5 py-2.5 text-left text-[13px] leading-snug text-[#374151] transition-colors hover:border-sky-400 hover:bg-[#F9FAFB]"
          >
            {question}
          </button>
        ))}
      </div>
    </div>
  );
}
