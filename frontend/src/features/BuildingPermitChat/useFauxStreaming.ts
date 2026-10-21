import { useState, useEffect, useRef } from 'react';

const WORD_DELAY_MS = 25;

interface FauxStreamingResult {
  displayedText: string;
  isStreaming: boolean;
}

export function useFauxStreaming(
  fullText: string,
  onComplete: () => void
): FauxStreamingResult {
  const [displayedText, setDisplayedText] = useState('');
  const [isStreaming, setIsStreaming] = useState(false);
  const onCompleteRef = useRef(onComplete);
  onCompleteRef.current = onComplete;

  useEffect(() => {
    if (!fullText) {
      setDisplayedText('');
      setIsStreaming(false);
      return;
    }

    setDisplayedText('');
    setIsStreaming(true);

    const words = fullText.split(' ');
    let wordIndex = 0;
    let timeoutId: ReturnType<typeof setTimeout>;

    function showNextWord() {
      if (wordIndex >= words.length) {
        setIsStreaming(false);
        onCompleteRef.current();
        return;
      }
      const prefix = wordIndex === 0 ? '' : ' ';
      setDisplayedText(prev => prev + prefix + words[wordIndex]);
      wordIndex++;
      timeoutId = setTimeout(showNextWord, WORD_DELAY_MS);
    }

    timeoutId = setTimeout(showNextWord, WORD_DELAY_MS);

    return () => clearTimeout(timeoutId);
  }, [fullText]);

  return { displayedText, isStreaming };
}
