import React, { useMemo, useState } from 'react';
import clsx from 'clsx';
import Layout from '@theme/Layout';
import data from '../data/availability.json';
import styles from './availability.module.css';

// A release is "major.minor"; compare them as numbers (6.8 comes before 6.12).
const num = (v) => v.split('.').slice(0, 2).map(Number);
const before = (a, b) => {
  const [x, y] = [num(a), num(b)];
  return x[0] !== y[0] ? x[0] < y[0] : x[1] < y[1];
};

// yes: measured, a program of this type loaded calling the helper. no: measured and refused, or the kernel predates the helper.
// unknown: the kernel is not one measured, and has the helper's release or a later one, so whether a program type may call it is not known here.
function helperCell(helper, kernel, type) {
  if (before(kernel.kernel, helper.since)) return { state: 'no', why: `Added in ${helper.since}; ${kernel.release} is older.` };
  if (!kernel.measured) return { state: 'unknown', why: `Not measured on ${kernel.release}.` };
  const types = helper.allowed[kernel.kernel] ?? [];
  if (type === 'any') {
    return types.length
      ? { state: 'yes', why: `Loaded on ${kernel.release} as ${types.length} of ${data.programTypes.length} program types: ${types.join(', ')}.` }
      : { state: 'no', why: `No program type loaded it on ${kernel.release}.` };
  }
  return types.includes(type)
    ? { state: 'yes', why: `A ${type} program calling it loaded on ${kernel.release}.` }
    : { state: 'no', why: `A ${type} program calling it was refused on ${kernel.release}.` };
}

// A map or program type has the release it first appeared in: a kernel from then on has it.
function sinceCell(item, kernel) {
  return before(kernel.kernel, item.since)
    ? { state: 'no', why: `Added in ${item.since}; ${kernel.release} is older.` }
    : { state: 'yes', why: `In the kernel since ${item.since}.` };
}

const Mark = ({ state, why }) => (
  <span className={clsx(styles.mark, styles[state])} title={why} aria-label={why} role="img">
    {state === 'yes' ? (
      <svg viewBox="0 0 16 16" width="16" height="16"><path d="M3 8.5l3.2 3.2L13 4.8" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" /></svg>
    ) : state === 'no' ? (
      <svg viewBox="0 0 16 16" width="16" height="16"><path d="M4 4l8 8M12 4l-8 8" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" /></svg>
    ) : (
      <svg viewBox="0 0 16 16" width="16" height="16"><circle cx="8" cy="8" r="2" fill="currentColor" /></svg>
    )}
  </span>
);

function KernelHeader({ kernels }) {
  return kernels.map((k) => (
    <th key={k.kernel} className={styles.kernel} title={`${k.release}${k.measured ? ': helpers measured' : ''}${k.ci ? '; tests run in CI' : ''}`}>
      <div className={styles.kernelName}>{k.kernel}</div>
      <div className={styles.kernelTags}>
        {k.measured && <span className={styles.tag}>measured</span>}
        {k.ci && <span className={clsx(styles.tag, styles.tagCi)}>{k.compilerTests ? 'CI+compiler' : 'CI'}</span>}
      </div>
    </th>
  ));
}

function Helpers() {
  const [type, setType] = useState('any');
  const [query, setQuery] = useState('');
  const rows = useMemo(() => {
    const q = query.trim().toLowerCase();
    return data.helpers.filter((h) => !q || h.name.includes(q) || String(h.id) === q);
  }, [query]);
  return (
    <>
      <div className={styles.controls}>
        <label>
          Program type{' '}
          <select value={type} onChange={(e) => setType(e.target.value)}>
            <option value="any">Any (some type may call it)</option>
            {data.programTypes.map((t) => (
              <option key={t} value={t}>{t}</option>
            ))}
          </select>
        </label>
        <input type="search" placeholder="Filter by name or id" value={query} onChange={(e) => setQuery(e.target.value)} />
        <span className={styles.count}>{rows.length} of {data.helpers.length} helpers</span>
      </div>
      <div className={styles.scroll}>
        <table className={styles.matrix}>
          <thead>
            <tr>
              <th className={styles.sticky}>Helper</th>
              <th>Since</th>
              <KernelHeader kernels={data.kernels} />
            </tr>
          </thead>
          <tbody>
            {rows.map((h) => (
              <tr key={h.id}>
                <td className={styles.sticky}>
                  <a href={`https://docs.ebpf.io/linux/helper-function/${h.name}/`} target="_blank" rel="noreferrer">
                    <code>{h.name}</code>
                  </a>
                  <span className={styles.id}>#{h.id}</span>
                </td>
                <td className={styles.since}>{h.since}</td>
                {data.kernels.map((k) => (
                  <td key={k.kernel}><Mark {...helperCell(h, k, type)} /></td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}

function SinceTable({ items, label }) {
  return (
    <div className={styles.scroll}>
      <table className={styles.matrix}>
        <thead>
          <tr>
            <th className={styles.sticky}>{label}</th>
            <th>Since</th>
            <KernelHeader kernels={data.kernels} />
          </tr>
        </thead>
        <tbody>
          {items.map((m) => (
            <tr key={m.name}>
              <td className={styles.sticky}><code>{m.name}</code></td>
              <td className={styles.since}>{m.since}</td>
              {data.kernels.map((k) => (
                <td key={k.kernel}><Mark {...sinceCell(m, k)} /></td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export default function Availability() {
  const [tab, setTab] = useState('helpers');
  const tabs = [
    ['helpers', 'Helpers'],
    ['programs', 'Program types'],
    ['maps', 'Map types'],
  ];
  return (
    <Layout title="Availability" description="Which eBPF helpers, program types and map types each Linux kernel has.">
      <main className={clsx('container', styles.page)}>
        <h1>Availability</h1>
        <p className={styles.lead}>
          What each Linux kernel offers, as far as this project has data for it. Where it was measured, the cell is a green tick or a red cross; where it was not, it is a grey dot,
          not a guess.
        </p>
        <div className={styles.legend}>
          <span><Mark state="yes" why="" /> available</span>
          <span><Mark state="no" why="" /> not available: refused when measured, or the kernel is older than the feature</span>
          <span><Mark state="unknown" why="" /> not measured on this kernel</span>
        </div>
        <ul className={styles.notes}>
          <li><span className={styles.tag}>measured</span> A program that calls the helper was loaded, as each program type, on that kernel (<code>eng/gen-helper-probes.sh</code>; the results are in <code>eng/helper-probes</code>).</li>
          <li><span className={clsx(styles.tag, styles.tagCi)}>CI</span> The kernel the Linux test suite runs on in CI, booted in QEMU; <span className={clsx(styles.tag, styles.tagCi)}>CI+compiler</span> also runs the tests of programs compiled from C# (the compiler's floor is 5.15).</li>
          <li>A kernel older than a feature's first release is a cross whether or not it was measured. The release comes from the kernel's own headers (helpers) and from the kernel's history (map and program types).</li>
        </ul>
        <div className="tabs-container">
          <ul className="tabs tabs--block">
            {tabs.map(([id, label]) => (
              <li key={id} className={clsx('tabs__item', tab === id && 'tabs__item--active')} onClick={() => setTab(id)}>{label}</li>
            ))}
          </ul>
        </div>
        <div className={styles.panel}>
          {tab === 'helpers' && <Helpers />}
          {tab === 'programs' && <SinceTable items={data.programs} label="Program type" />}
          {tab === 'maps' && <SinceTable items={data.maps} label="Map type" />}
        </div>
      </main>
    </Layout>
  );
}
