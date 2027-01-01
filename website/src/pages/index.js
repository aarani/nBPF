import React from 'react';
import clsx from 'clsx';
import Link from '@docusaurus/Link';
import Layout from '@theme/Layout';
import CodeBlock from '@theme/CodeBlock';
import Tabs from '@theme/Tabs';
import TabItem from '@theme/TabItem';
import styles from './index.module.css';

const kernelSample = `using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        if (!p.TryRead(14 + ip.Ihl * 4, out Udphdr udp)) return XdpAction.Pass;
        if (udp.Dest != BlockedPort) return XdpAction.Pass;

        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}`;

const hostSample = `using Nbpf.Core;

// A class generated for the program: its maps, programs and globals are typed members.
using var drop = XdpDropSkeleton.Load(new() { BlockedPort = 9999 });
using var link = drop.Filter.Attach("eth0");   // detaches when disposed

Console.WriteLine("dropping, press Enter to stop");
Console.ReadLine();
Console.WriteLine($"dropped {drop.Drops[0u]} packets");`;

const loaderSample = `using Nbpf.Core;
using Nbpf.Core.ObjectFile;

// Or load an object clang built: no libbpf, no native library.
using var obj = BpfObject.Load(File.ReadAllBytes("xdp_drop.bpf.o"));
using var attachment = obj.Programs["Filter"].AttachXdp("eth0");

var drops = obj.Maps["drops"].AsTyped<uint, ulong>();
Console.WriteLine($"dropped {drops[0u]} packets");`;

const features = [
  {
    icon: '⚡',
    title: 'A loader with no libbpf',
    text: 'Loads a BPF object into the kernel from managed code: it speaks bpf(2) directly and parses ELF and BTF itself. Maps, ring buffers, CO-RE and global data, on Linux 5.4 and newer.',
    to: '/learn/how-to/load-an-object',
  },
  {
    icon: '🧬',
    title: 'Write the program in C#',
    text: 'XDP, tc, tracepoint and kprobe programs as a restricted subset of C#. dotnet build turns them into a .bpf.o with no clang involved, and libbpf loads what comes out.',
    to: '/learn/tutorial/hello',
  },
  {
    icon: '🧩',
    title: 'Typed all the way down',
    text: 'Typed maps, one generated enum for every helper flag and return value, programs typed by the kind of hook they attach to, and a skeleton class with your maps and globals as members.',
    to: '/learn/concepts/maps',
  },
  {
    icon: '🔬',
    title: 'The whole kernel, by CO-RE',
    text: 'Every structure of the kernel BTF has generated, typed accessors, read with a CO-RE relocation and followed through pointers, so a tracing program reads task_struct in C#.',
    to: '/learn/concepts/kernel-data',
  },
  {
    icon: '📦',
    title: 'Nothing native to ship',
    text: 'Two meta packages split the code by where it runs: Nbpf.Kernel.All in the kernel, Nbpf.Userspace.All in your program. AOT-compatible, and no native dependency to carry.',
    to: '/learn/how-to/packages',
  },
  {
    icon: '🧪',
    title: 'Checked against real kernels',
    text: 'The loader is tested on Linux 5.4 to 7.4, and libbpf and bpftool load what the compiler writes: both are checked in CI, not assumed.',
    to: '/guide/docs/testing/testing-strategy',
  },
];

function Hero() {
  return (
    <header className={styles.hero}>
      <div className={styles.glow} aria-hidden="true" />
      <div className={clsx('container', styles.heroInner)}>
        <span className={styles.badge}>Preview · packages on nuget.org</span>
        <h1 className={styles.title}>
          eBPF for <span className={styles.gradient}>C#</span>
        </h1>
        <p className={styles.tagline}>
          Load BPF programs from managed code, or write them in C# and let{' '}
          <code>dotnet build</code> compile them. No libbpf, no clang, no native dependencies.
        </p>
        <div className={styles.buttons}>
          <Link className="button button--primary button--lg" to="/learn/tutorial/setup">
            Start the tutorial
          </Link>
          <Link className={clsx('button button--lg', styles.ghost)} to="/learn/concepts/what-is-ebpf">
            New to eBPF?
          </Link>
          <Link className={clsx('button button--lg', styles.ghost)} to="/api">
            API reference
          </Link>
          <Link className={clsx('button button--lg', styles.ghost)} href="https://github.com/aarani/nBPF">
            GitHub
          </Link>
        </div>
        <div className={styles.installs}>
          <div className={styles.install}>
            <span className={styles.where}>In the kernel</span>
            <span className={styles.prompt}>$</span>
            <code>dotnet add package Nbpf.Kernel.All --prerelease</code>
          </div>
          <div className={styles.install}>
            <span className={styles.where}>In your program</span>
            <span className={styles.prompt}>$</span>
            <code>dotnet add package Nbpf.Userspace.All --prerelease</code>
          </div>
        </div>
      </div>
    </header>
  );
}

function Showcase() {
  return (
    <section className={styles.showcase}>
      <div className="container">
        <h2 className={styles.sectionTitle}>The program and the host, both C#</h2>
        <p className={styles.sectionLead}>
          The program that runs in the kernel and the application that loads it are ordinary .NET projects. The host's build
          embeds the compiled object and writes a typed class for it.
        </p>
        <div className={styles.columns}>
          <div>
            <h3 className={styles.codeLabel}>In the kernel</h3>
            <CodeBlock language="csharp" title="XdpDrop.cs">{kernelSample}</CodeBlock>
          </div>
          <div>
            <h3 className={styles.codeLabel}>In your program</h3>
            <Tabs>
              <TabItem value="skeleton" label="Skeleton" default>
                <CodeBlock language="csharp" title="Program.cs">{hostSample}</CodeBlock>
              </TabItem>
              <TabItem value="loader" label="Load an object">
                <CodeBlock language="csharp" title="Program.cs">{loaderSample}</CodeBlock>
              </TabItem>
            </Tabs>
          </div>
        </div>
      </div>
    </section>
  );
}

function Features() {
  return (
    <section className={styles.features}>
      <div className="container">
        <div className={styles.grid}>
          {features.map((f) => (
            <Link key={f.title} to={f.to} className={styles.card}>
              <span className={styles.icon}>{f.icon}</span>
              <h3>{f.title}</h3>
              <p>{f.text}</p>
            </Link>
          ))}
        </div>
      </div>
    </section>
  );
}

function Cta() {
  return (
    <section className={styles.cta}>
      <div className="container">
        <h2>It is early software</h2>
        <p>
          Nothing here has a stable API yet, and the overview lists what does not work yet.
          Parts of the project are written with Claude, under the maintainer's supervision.
        </p>
        <Link className="button button--primary button--lg" to="/guide/overview#what-does-not-work-yet">
          What does not work yet
        </Link>
        <p className={styles.license}>
          nBPF is <strong>GPL-2.0-only</strong>. The kernel's structures it ships types for (<Link to="/api/Nbpf.Kernel.Types">Nbpf.Kernel.Types</Link>) are
          generated from the Linux kernel's BTF, and the kernel is GPL-2.0: <a href="https://github.com/aarani/nBPF/blob/main/src/Nbpf.Kernel.Types/NOTICE.md">read the notice</a>.
        </p>
      </div>
    </section>
  );
}

export default function Home() {
  return (
    <Layout
      title="eBPF for C#"
      description="Load eBPF programs from managed code, or write them in C#: no libbpf, no clang, no native dependencies.">
      <Hero />
      <main>
        <Features />
        <Showcase />
        <Cta />
      </main>
    </Layout>
  );
}
