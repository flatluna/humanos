import { BookOpen, Sparkles, Utensils, Landmark, ScrollText, Beaker, Cpu, Languages, HeartPulse, Briefcase, Palette, Compass, Hammer, PawPrint, Map, Users, Layers, Scale, Atom, FlaskConical, Dna, Brain, Lightbulb, TrendingUp, Globe2, Vote, Building2, Stethoscope, MessageSquare, Code2, BookText, Gavel } from 'lucide-react';
import type { LucideIcon } from 'lucide-react';

/** Maps a Subject code to an icon + accent gradient for the catalog UI.
 * Falls back to a generic icon for subjects not in this list (the seed
 * migration's 12 codes + the 3 pre-existing ones observed live). */
const SUBJECT_ICONS: Record<string, LucideIcon> = {
  matematicas: Sparkles,
  finanzas: Landmark,
  cocina: Utensils,
  historia: ScrollText,
  ciencia: Beaker,
  tecnologia: Cpu,
  idiomas: Languages,
  'salud-bienestar': HeartPulse,
  negocios: Briefcase,
  'arte-creatividad': Palette,
  'desarrollo-personal': Compass,
  oficios: Hammer,
  animales: PawPrint,
  geografia: Map,
  'recursos-humanos': Users,
  leyes: Scale,
  fisica: Atom,
  quimica: FlaskConical,
  biologia: Dna,
  psicologia: Brain,
  filosofia: Lightbulb,
  economia: TrendingUp,
  'ciencias-sociales': Globe2,
  'ciencias-politicas': Vote,
  arquitectura: Building2,
  medicina: Stethoscope,
  comunicacion: MessageSquare,
  'ciencias-computacion': Code2,
  literatura: BookText,
  derecho: Gavel,
};

export function getSubjectIcon(code: string | null | undefined): LucideIcon {
  if (!code) return Layers;
  return SUBJECT_ICONS[code] ?? BookOpen;
}

const SUBJECT_GRADIENTS: Record<string, string> = {
  matematicas: 'from-indigo-500 to-blue-500',
  finanzas: 'from-emerald-500 to-teal-500',
  cocina: 'from-orange-500 to-amber-500',
  historia: 'from-amber-600 to-yellow-600',
  ciencia: 'from-cyan-500 to-sky-500',
  tecnologia: 'from-violet-500 to-purple-500',
  idiomas: 'from-pink-500 to-rose-500',
  'salud-bienestar': 'from-rose-500 to-red-500',
  negocios: 'from-slate-500 to-slate-600',
  'arte-creatividad': 'from-fuchsia-500 to-pink-500',
  'desarrollo-personal': 'from-teal-500 to-emerald-500',
  oficios: 'from-stone-500 to-neutral-600',
  animales: 'from-lime-500 to-green-500',
  geografia: 'from-blue-500 to-cyan-500',
  'recursos-humanos': 'from-purple-500 to-indigo-500',
  leyes: 'from-slate-600 to-zinc-600',
  fisica: 'from-blue-600 to-indigo-600',
  quimica: 'from-emerald-600 to-cyan-600',
  biologia: 'from-green-600 to-lime-600',
  psicologia: 'from-rose-600 to-pink-600',
  filosofia: 'from-amber-500 to-orange-600',
  economia: 'from-teal-600 to-emerald-600',
  'ciencias-sociales': 'from-sky-600 to-blue-600',
  'ciencias-politicas': 'from-red-600 to-rose-600',
  arquitectura: 'from-stone-600 to-amber-700',
  medicina: 'from-red-500 to-rose-500',
  comunicacion: 'from-violet-600 to-fuchsia-600',
  'ciencias-computacion': 'from-indigo-600 to-violet-600',
  literatura: 'from-yellow-600 to-amber-600',
  derecho: 'from-zinc-700 to-slate-700',
};

export function getSubjectGradient(code: string | null | undefined): string {
  if (!code) return 'from-brand-500 to-accent-500';
  return SUBJECT_GRADIENTS[code] ?? 'from-brand-500 to-accent-500';
}
