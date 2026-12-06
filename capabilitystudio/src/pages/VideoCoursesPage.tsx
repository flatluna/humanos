import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, Clapperboard, Search } from 'lucide-react';
import LoadingSpinner from '../components/LoadingSpinner';
import StructuredLearningDocumentCard from '../components/StructuredLearningDocumentCard';
import {
  getStructuredLearningDocuments,
  type StructuredLearningDocumentSummary,
} from '../lib/api/structuredLearningApi';

export default function VideoCoursesPage() {
  const { t, i18n } = useTranslation();
  const [documents, setDocuments] = useState<StructuredLearningDocumentSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const isSpanish = i18n.language.toLowerCase().startsWith('es');

  useEffect(() => {
    let cancelled = false;

    getStructuredLearningDocuments()
      .then((items) => {
        if (!cancelled) {
          setDocuments(items.filter((item) => Boolean(item.SourceVideoId)));
        }
      })
      .catch((err: Error) => {
        if (!cancelled) setError(err.message);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  const filteredDocuments = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    if (!query) return documents;
    return documents.filter((document) => document.DocumentName.toLocaleLowerCase().includes(query));
  }, [documents, search]);

  return (
    <div className="mx-auto max-w-7xl px-6 py-10">
      <div className="mb-8 flex flex-col gap-5 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <div className="flex items-center gap-3">
            <div className="flex h-11 w-11 items-center justify-center rounded-xl bg-sky-500/15 text-sky-300 ring-1 ring-sky-400/25">
              <Clapperboard className="h-5 w-5" />
            </div>
            <div>
              <h1 className="text-2xl font-bold text-white">{t('nav.videoCourses')}</h1>
              <p className="mt-1 text-sm text-slate-400">
                {isSpanish
                  ? 'Cursos que ya fueron generados a partir de un video.'
                  : 'Courses already generated from a source video.'}
              </p>
            </div>
          </div>
        </div>

        <div className="relative w-full sm:max-w-sm">
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" />
          <input
            type="search"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder={isSpanish ? 'Buscar curso de video...' : 'Search video course...'}
            className="w-full rounded-xl border border-white/10 bg-white/[0.04] py-2.5 pl-9 pr-4 text-sm text-white placeholder:text-slate-500 focus:border-sky-400/50 focus:outline-none focus:ring-2 focus:ring-sky-500/25"
          />
        </div>
      </div>

      {loading && <LoadingSpinner label={isSpanish ? 'Cargando cursos de video...' : 'Loading video courses...'} />}

      {!loading && error && (
        <div className="flex items-center gap-2 rounded-xl border border-red-500/30 bg-red-500/10 px-4 py-3 text-sm text-red-300">
          <AlertTriangle className="h-5 w-5 shrink-0" />
          {error}
        </div>
      )}

      {!loading && !error && filteredDocuments.length === 0 && (
        <div className="rounded-2xl border border-white/10 bg-white/[0.02] p-12 text-center text-slate-400">
          {search.trim()
            ? (isSpanish ? 'No hay cursos de video que coincidan con la búsqueda.' : 'No video courses match your search.')
            : (isSpanish
              ? 'Aún no se han generado cursos desde video.'
              : 'No courses have been generated from video yet.')}
        </div>
      )}

      {!loading && !error && filteredDocuments.length > 0 && (
        <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
          {filteredDocuments.map((document) => (
            <StructuredLearningDocumentCard
              key={document.StructuredLearningDocumentId}
              document={document}
            />
          ))}
        </div>
      )}
    </div>
  );
}
