import React, { useEffect, useState } from 'react';
import useBaseUrl from '@docusaurus/useBaseUrl';
import { useLocation } from '@docusaurus/router';
import Layout from '@theme/Layout';
import styles from './playground.module.css';

// VS Code for the Web with the nBPF extension, in a frame (playground/, built by the Website workflow into static/playground-app). Nothing of it is
// downloaded until it is asked for: by the button, or by a chapter's "Open in VS Code" link, which names a sample.
export default function Playground() {
  const app = useBaseUrl('/playground-app/index.html');
  const { search } = useLocation();
  const asked = new URLSearchParams(search).get('sample');
  const [sample, setSample] = useState(null);
  useEffect(() => setSample(asked), [asked]);

  return (
    <Layout title="Playground" description="Write nBPF programs in VS Code, in your browser" noFooter>
      {sample ? (
        <iframe className={styles.frame} title="VS Code with nBPF" src={`${app}?sample=${encodeURIComponent(sample)}`} allow="clipboard-read; clipboard-write" />
      ) : (
        <main className={styles.start}>
          <h1>Playground</h1>
          <p>
            VS Code in your browser, with completion, errors from the C# and nBPF compilers, and the typed classes your application gets. Nothing is installed and
            nothing is sent anywhere. Programs are compiled but not run: that needs a Linux kernel.
          </p>
          <p>The first visit downloads about 60 MB.</p>
          <button type="button" className="button button--primary button--lg" onClick={() => setSample('Counter')}>
            Open VS Code
          </button>
        </main>
      )}
    </Layout>
  );
}
