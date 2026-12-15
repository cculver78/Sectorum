import React from 'react';

export interface ManualSection {
  id: string;
  number: number;
  title: string;
  label: string;
  rawContent: string;
  searchIndex: string;
}

/**
 * Splits raw markdown manual text into top-level sections based on ## N. Title
 */
export function parseManualSections(markdown: string): ManualSection[] {
  const lines = markdown.split(/\r?\n/);
  const sections: ManualSection[] = [];

  let currentSection: Partial<ManualSection> | null = null;
  let currentLines: string[] = [];

  const finishCurrentSection = () => {
    if (currentSection && currentSection.id) {
      const raw = currentLines.join('\n').trim();
      currentSection.rawContent = raw;
      currentSection.searchIndex = `${currentSection.label} ${raw}`.toLowerCase();
      sections.push(currentSection as ManualSection);
    }
  };

  for (const line of lines) {
    const headingMatch = line.match(/^##\s+(\d+)\.\s*(.+)$/);
    if (headingMatch) {
      finishCurrentSection();
      const num = parseInt(headingMatch[1], 10);
      const title = headingMatch[2].trim();
      currentSection = {
        id: `section-${num}`,
        number: num,
        title,
        label: `${num}. ${title}`,
      };
      currentLines = [];
    } else if (currentSection) {
      currentLines.push(line);
    }
  }

  finishCurrentSection();
  return sections;
}

/**
 * Renders inline markdown text (bold, code, etc.) safely into React nodes
 */
export function renderInlineMarkdown(text: string): React.ReactNode {
  // Tokenize `code` and **bold**
  const parts: React.ReactNode[] = [];
  const regex = /(`[^`]+`|\*\*[^*]+\*\*)/g;
  let lastIndex = 0;
  let match: RegExpExecArray | null;

  while ((match = regex.exec(text)) !== null) {
    if (match.index > lastIndex) {
      parts.push(text.substring(lastIndex, match.index));
    }
    const token = match[0];
    if (token.startsWith('`') && token.endsWith('`')) {
      parts.push(
        <code
          key={match.index}
          style={{
            backgroundColor: '#eaeaea',
            padding: '1px 4px',
            borderRadius: '2px',
            fontFamily: 'monospace',
            fontSize: '12px',
          }}
        >
          {token.slice(1, -1)}
        </code>
      );
    } else if (token.startsWith('**') && token.endsWith('**')) {
      parts.push(<strong key={match.index}>{token.slice(2, -2)}</strong>);
    }
    lastIndex = match.index + token.length;
  }

  if (lastIndex < text.length) {
    parts.push(text.substring(lastIndex));
  }

  return parts.length > 0 ? parts : text;
}

/**
 * Renders a Markdown section into Windows 3.1 styled elements
 */
export function renderMarkdownBlock(content: string): React.ReactNode {
  const lines = content.split(/\r?\n/);
  const elements: React.ReactNode[] = [];
  let i = 0;

  while (i < lines.length) {
    const line = lines[i];

    // Empty lines
    if (!line.trim()) {
      i++;
      continue;
    }

    // Code blocks ```
    if (line.trim().startsWith('```')) {
      const codeLines: string[] = [];
      i++;
      while (i < lines.length && !lines[i].trim().startsWith('```')) {
        codeLines.push(lines[i]);
        i++;
      }
      i++; // skip closing ```
      elements.push(
        <pre
          key={`code-${i}`}
          style={{
            backgroundColor: '#000000',
            color: '#00ff00',
            padding: '8px 10px',
            fontFamily: 'Courier New, monospace',
            fontSize: '12px',
            borderRadius: '2px',
            overflowX: 'auto',
            margin: '8px 0',
            lineHeight: '1.4',
            whiteSpace: 'pre-wrap',
          }}
        >
          {codeLines.join('\n')}
        </pre>
      );
      continue;
    }

    // Tables (| Col 1 | Col 2 |)
    if (line.trim().startsWith('|')) {
      const tableLines: string[] = [];
      while (i < lines.length && lines[i].trim().startsWith('|')) {
        tableLines.push(lines[i].trim());
        i++;
      }

      if (tableLines.length >= 2) {
        const headerRow = tableLines[0]
          .split('|')
          .slice(1, -1)
          .map((c) => c.trim());
        const dataRows = tableLines
          .slice(2)
          .map((row) =>
            row
              .split('|')
              .slice(1, -1)
              .map((c) => c.trim())
          );

        elements.push(
          <div key={`table-${i}`} style={{ overflowX: 'auto', margin: '8px 0' }}>
            <table
              style={{
                width: '100%',
                borderCollapse: 'collapse',
                fontSize: '12px',
              }}
            >
              <thead>
                <tr
                  style={{
                    backgroundColor: '#e0e0e0',
                    borderBottom: '1px solid #808080',
                    textAlign: 'left',
                  }}
                >
                  {headerRow.map((h, idx) => (
                    <th key={idx} style={{ padding: '4px 6px' }}>
                      {renderInlineMarkdown(h)}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {dataRows.map((row, rIdx) => (
                  <tr
                    key={rIdx}
                    style={{
                      borderBottom: '1px solid #eee',
                      backgroundColor: rIdx % 2 === 1 ? '#f9f9f9' : 'transparent',
                    }}
                  >
                    {row.map((cell, cIdx) => (
                      <td key={cIdx} style={{ padding: '4px 6px' }}>
                        {renderInlineMarkdown(cell)}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        );
      }
      continue;
    }

    // Headings ### or ####
    if (line.startsWith('### ')) {
      elements.push(
        <h4
          key={`h4-${i}`}
          style={{
            margin: '12px 0 6px 0',
            borderBottom: '1px solid #d0d0d0',
            paddingBottom: '2px',
            fontSize: '14px',
          }}
        >
          {renderInlineMarkdown(line.replace(/^###\s+/, ''))}
        </h4>
      );
      i++;
      continue;
    }

    if (line.startsWith('#### ')) {
      elements.push(
        <h5
          key={`h5-${i}`}
          style={{ margin: '10px 0 4px 0', fontSize: '13px', fontWeight: 'bold' }}
        >
          {renderInlineMarkdown(line.replace(/^####\s+/, ''))}
        </h5>
      );
      i++;
      continue;
    }

    // Bullet or Numbered Lists
    if (line.trim().startsWith('- ') || /^\d+\.\s+/.test(line.trim())) {
      const listItems: { isNumbered: boolean; text: string }[] = [];
      while (
        i < lines.length &&
        (lines[i].trim().startsWith('- ') || /^\d+\.\s+/.test(lines[i].trim()))
      ) {
        const itemLine = lines[i].trim();
        const isNumbered = /^\d+\.\s+/.test(itemLine);
        const itemText = isNumbered
          ? itemLine.replace(/^\d+\.\s+/, '')
          : itemLine.replace(/^-\s+/, '');
        listItems.push({ isNumbered, text: itemText });
        i++;
      }

      elements.push(
        <ul key={`list-${i}`} style={{ paddingLeft: '22px', margin: '6px 0' }}>
          {listItems.map((item, idx) => (
            <li key={idx} style={{ marginBottom: '4px', lineHeight: '1.4' }}>
              {renderInlineMarkdown(item.text)}
            </li>
          ))}
        </ul>
      );
      continue;
    }

    // Standard Paragraph
    elements.push(
      <p key={`p-${i}`} style={{ margin: '6px 0', lineHeight: '1.4' }}>
        {renderInlineMarkdown(line)}
      </p>
    );
    i++;
  }

  return elements;
}
