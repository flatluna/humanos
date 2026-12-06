import {
  BookOpen,
  Users,
  GraduationCap,
  Award,
  DollarSign,
  Building2,
  Megaphone,
  History,
  FileText,
  type LucideIcon,
} from 'lucide-react';

/**
 * Renders the agent-generated Ficha Técnica markdown as a colorful,
 * "institutional document" style view (icons, section cards, tables)
 * instead of a plain <pre> block — used both inside the modal and in the
 * print/PDF-export view (see handlePrint in FichaTecnicaModal.tsx).
 */

interface SectionIconRule {
  match: RegExp;
  icon: LucideIcon;
  gradient: string;
}

const SECTION_ICON_RULES: SectionIconRule[] = [
  { match: /datos generales/i, icon: FileText, gradient: 'from-indigo-600 to-blue-600' },
  { match: /coordinadores acad/i, icon: Users, gradient: 'from-violet-600 to-purple-600' },
  { match: /informaci[oó]n acad[eé]mica del certificado/i, icon: BookOpen, gradient: 'from-emerald-600 to-teal-600' },
  { match: /informaci[oó]n acad[eé]mica de la certificaci[oó]n/i, icon: GraduationCap, gradient: 'from-cyan-600 to-sky-600' },
  { match: /costos acad[eé]micos/i, icon: DollarSign, gradient: 'from-amber-600 to-orange-600' },
  { match: /acreditaci[oó]n/i, icon: Award, gradient: 'from-fuchsia-600 to-pink-600' },
  { match: /informaci[oó]n comercial/i, icon: Megaphone, gradient: 'from-rose-600 to-red-600' },
  { match: /control de cambios/i, icon: History, gradient: 'from-slate-600 to-slate-500' },
];

function iconForSection(title: string): { icon: LucideIcon; gradient: string } {
  const rule = SECTION_ICON_RULES.find((r) => r.match.test(title));
  return rule ? { icon: rule.icon, gradient: rule.gradient } : { icon: Building2, gradient: 'from-indigo-600 to-blue-600' };
}

// ---- Minimal markdown parsing tailored to the agent's known output shape ----
// (H1/H2/H3 headings, GFM-style tables, "- " bullet lists, **bold** spans).

type Block =
  | { type: 'heading'; level: 2 | 3 | 4; text: string }
  | { type: 'table'; headers: string[]; rows: string[][] }
  | { type: 'list'; items: string[] }
  | { type: 'paragraph'; text: string };

interface Section {
  title: string;
  blocks: Block[];
}

function isTableRow(line: string): boolean {
  return /^\s*\|.*\|\s*$/.test(line);
}

function isTableSeparator(line: string): boolean {
  return /^\s*\|?[\s:|-]+\|?\s*$/.test(line) && line.includes('-');
}

function splitTableRow(line: string): string[] {
  const trimmed = line.trim().replace(/^\|/, '').replace(/\|$/, '');
  return trimmed.split('|').map((cell) => cell.trim());
}

function parseSections(markdown: string): Section[] {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  const sections: Section[] = [];
  let current: Section | null = null;
  let i = 0;

  while (i < lines.length) {
    const line = lines[i];

    if (/^#\s+/.test(line)) {
      current = { title: line.replace(/^#\s+/, '').trim(), blocks: [] };
      sections.push(current);
      i++;
      continue;
    }

    if (!current) {
      // Content before the first H1 (shouldn't normally happen) — start an implicit section.
      current = { title: 'Ficha Técnica', blocks: [] };
      sections.push(current);
    }

    if (/^##\s+/.test(line)) {
      current.blocks.push({ type: 'heading', level: 2, text: line.replace(/^##\s+/, '').trim() });
      i++;
      continue;
    }
    if (/^###\s+/.test(line)) {
      current.blocks.push({ type: 'heading', level: 3, text: line.replace(/^###\s+/, '').trim() });
      i++;
      continue;
    }
    if (/^####\s+/.test(line)) {
      current.blocks.push({ type: 'heading', level: 4, text: line.replace(/^####\s+/, '').trim() });
      i++;
      continue;
    }

    if (isTableRow(line) && i + 1 < lines.length && isTableSeparator(lines[i + 1])) {
      const headers = splitTableRow(line);
      i += 2;
      const rows: string[][] = [];
      while (i < lines.length && isTableRow(lines[i])) {
        rows.push(splitTableRow(lines[i]));
        i++;
      }
      current.blocks.push({ type: 'table', headers, rows });
      continue;
    }

    if (/^\s*[-*]\s+/.test(line)) {
      const items: string[] = [];
      while (i < lines.length && /^\s*[-*]\s+/.test(lines[i])) {
        items.push(lines[i].replace(/^\s*[-*]\s+/, '').trim());
        i++;
      }
      current.blocks.push({ type: 'list', items });
      continue;
    }

    if (line.trim() === '') {
      i++;
      continue;
    }

    // Accumulate consecutive plain lines into one paragraph.
    const paraLines = [line.trim()];
    i++;
    while (
      i < lines.length &&
      lines[i].trim() !== '' &&
      !/^#{1,4}\s+/.test(lines[i]) &&
      !isTableRow(lines[i]) &&
      !/^\s*[-*]\s+/.test(lines[i])
    ) {
      paraLines.push(lines[i].trim());
      i++;
    }
    current.blocks.push({ type: 'paragraph', text: paraLines.join(' ') });
  }

  return sections;
}

function renderInline(text: string) {
  // Supports **bold** spans only — enough for the agent's output style.
  const parts = text.split(/(\*\*[^*]+\*\*)/g);
  return parts.map((part, idx) => {
    if (part.startsWith('**') && part.endsWith('**')) {
      return (
        <strong key={idx} className="font-semibold text-[#0f172a]">
          {part.slice(2, -2)}
        </strong>
      );
    }
    return <span key={idx}>{part}</span>;
  });
}

function BlockView({ block, accent }: { block: Block; accent: string }) {
  if (block.type === 'heading') {
    const sizeClass = block.level === 2 ? 'text-lg font-bold' : block.level === 3 ? 'text-base font-semibold' : 'text-sm font-semibold';
    return (
      <h4 className={`${sizeClass} text-[#1e293b] mt-4 mb-2 pb-1 border-b-2`} style={{ borderColor: accent }}>
        {block.text}
      </h4>
    );
  }
  if (block.type === 'table') {
    return (
      <div className="overflow-x-auto my-3 rounded-lg border border-[#e2e8f0] shadow-sm">
        <table className="min-w-full text-sm">
          <thead>
            <tr style={{ backgroundColor: accent }}>
              {block.headers.map((h, idx) => (
                <th key={idx} className="px-3 py-2 text-left font-semibold text-[#ffffff] whitespace-pre-wrap">
                  {renderInline(h)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {block.rows.map((row, rIdx) => (
              <tr key={rIdx} style={{ backgroundColor: rIdx % 2 === 0 ? '#ffffff' : '#f8fafc' }}>
                {row.map((cell, cIdx) => (
                  <td key={cIdx} className="px-3 py-2 align-top text-[#334155] whitespace-pre-wrap">
                    {renderInline(cell)}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    );
  }
  if (block.type === 'list') {
    return (
      <ul className="my-2 space-y-1.5">
        {block.items.map((item, idx) => (
          <li key={idx} className="flex items-start gap-2 text-sm text-[#334155]">
            <span className="mt-1.5 h-1.5 w-1.5 rounded-full flex-shrink-0" style={{ backgroundColor: accent }} />
            <span>{renderInline(item)}</span>
          </li>
        ))}
      </ul>
    );
  }
  return <p className="text-sm leading-relaxed text-[#334155] my-2">{renderInline(block.text)}</p>;
}

const SECTION_ACCENTS: Record<string, string> = {
  'from-indigo-600 to-blue-600': '#4f46e5',
  'from-violet-600 to-purple-600': '#7c3aed',
  'from-emerald-600 to-teal-600': '#0d9488',
  'from-cyan-600 to-sky-600': '#0284c7',
  'from-amber-600 to-orange-600': '#d97706',
  'from-fuchsia-600 to-pink-600': '#c026d3',
  'from-rose-600 to-red-600': '#e11d48',
  'from-slate-600 to-slate-500': '#475569',
};

export default function FichaTecnicaDocumentView({
  markdown,
  certificateName,
  generatedAtUtc,
}: {
  markdown: string;
  certificateName?: string;
  generatedAtUtc?: string | null;
}) {
  const sections = parseSections(markdown);

  return (
    <div className="bg-[#ffffff] rounded-xl shadow-lg overflow-hidden">
      {/* Cover / letterhead */}
      <div className="bg-gradient-to-r from-indigo-700 via-blue-700 to-sky-600 text-[#ffffff] px-8 py-10 text-center">
        <p className="text-xs uppercase tracking-[0.3em] text-indigo-200 font-semibold mb-3">
          Tecnológico de Monterrey · Educación Continua
        </p>
        <h1 className="text-2xl sm:text-3xl font-bold leading-tight">Ficha Técnica Académica</h1>
        {certificateName && <p className="text-lg text-indigo-100 mt-2">{certificateName}</p>}
        {generatedAtUtc && (
          <p className="text-xs text-indigo-200 mt-4">
            Generada el {new Date(generatedAtUtc).toLocaleString('es-MX', { dateStyle: 'long', timeStyle: 'short' })}
          </p>
        )}
      </div>

      <div className="p-6 sm:p-8 space-y-6">
        {sections.map((section, idx) => {
          const { icon: Icon, gradient } = iconForSection(section.title);
          const accent = SECTION_ACCENTS[gradient] ?? '#4f46e5';
          return (
            <section key={idx} className="rounded-xl border border-[#e2e8f0] overflow-hidden break-inside-avoid">
              <div className={`flex items-center gap-3 px-4 py-3 bg-gradient-to-r ${gradient}`}>
                <div className="w-8 h-8 rounded-lg bg-[#ffffff]/20 flex items-center justify-center flex-shrink-0">
                  <Icon size={18} className="text-[#ffffff]" />
                </div>
                <h3 className="text-sm sm:text-base font-bold text-[#ffffff] tracking-wide uppercase">{section.title}</h3>
              </div>
              <div className="px-4 py-3 bg-[#ffffff]">
                {section.blocks.map((block, bIdx) => (
                  <BlockView key={bIdx} block={block} accent={accent} />
                ))}
              </div>
            </section>
          );
        })}
      </div>
    </div>
  );
}
