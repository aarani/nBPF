// @ts-check
import { themes as prismThemes } from 'prism-react-renderer';

// The site is served from https://nbpf.io (GitHub Pages with a custom domain: static/CNAME names it, and the domain is set in the repository's Pages settings).
// Its pages come from three places: src/pages (the landing page, React), docs/learn (written by hand for people learning eBPF and nBPF:
// the concepts, the tutorial, the how-to pages; their code samples are checked against examples/Tutorial by eng/gen-site-docs.cs)
// and docs/guide and docs/api, which eng/gen-site-docs.sh writes from the repository's Markdown files (the "Project" section) and the
// XML documentation of the libraries. The generated two are not checked in.

/** @type {import('@docusaurus/types').Config} */
const config = {
  title: 'nBPF',
  tagline: 'eBPF for C#, with no libbpf and no native dependencies',
  favicon: 'img/logo.svg',

  url: 'https://nbpf.io',
  baseUrl: '/',
  organizationName: 'aarani',
  projectName: 'nBPF',
  trailingSlash: false,

  onBrokenLinks: 'throw',
  onBrokenAnchors: 'warn',

  // The repository's own .md files and the generated API pages are plain CommonMark (they have braces and angle brackets,
  // generic types, that MDX would read as JSX); only .mdx files are MDX.
  markdown: {
    format: 'detect',
    hooks: { onBrokenMarkdownLinks: 'warn' },
  },

  i18n: { defaultLocale: 'en', locales: ['en'] },

  presets: [
    [
      'classic',
      /** @type {import('@docusaurus/preset-classic').Options} */
      ({
        docs: {
          routeBasePath: '/',
          sidebarPath: './sidebars.js',
          editUrl: undefined,
        },
        blog: {
          routeBasePath: 'blog',
          showReadingTime: true,
          blogSidebarCount: 'ALL',
          blogSidebarTitle: 'All posts',
          feedOptions: { type: ['rss', 'atom'], copyright: 'Copyright © 2026 Afshin Arani' },
        },
        theme: { customCss: './src/css/custom.css' },
      }),
    ],
  ],

  themes: [
    [
      '@easyops-cn/docusaurus-search-local',
      /** @type {import('@easyops-cn/docusaurus-search-local').PluginOptions} */
      ({
        hashed: true,
        docsRouteBasePath: '/',
        indexBlog: true,
        blogRouteBasePath: 'blog',
        highlightSearchTermsOnTargetPage: true,
        searchResultLimits: 12,
      }),
    ],
  ],

  themeConfig:
    /** @type {import('@docusaurus/preset-classic').ThemeConfig} */
    ({
      colorMode: { defaultMode: 'dark', respectPrefersColorScheme: true },
      navbar: {
        title: 'nBPF',
        logo: { alt: 'nBPF', src: 'img/logo.svg' },
        items: [
          { type: 'docSidebar', sidebarId: 'learn', position: 'left', label: 'Learn' },
          { type: 'docSidebar', sidebarId: 'api', position: 'left', label: 'API reference' },
          { to: '/availability', label: 'Availability', position: 'left' },
          { to: '/playground', label: 'Playground', position: 'left' },
          { type: 'docSidebar', sidebarId: 'guide', position: 'left', label: 'Project' },
          { to: '/blog', label: 'Blog', position: 'left' },
          { href: 'https://www.nuget.org/packages/Nbpf.Core', label: 'NuGet', position: 'right' },
          { href: 'https://github.com/aarani/nBPF', label: 'GitHub', position: 'right' },
        ],
      },
      footer: {
        style: 'dark',
        links: [
          {
            title: 'Learn',
            items: [
              { label: 'Start here', to: '/learn' },
              { label: 'eBPF in small steps', to: '/learn/concepts/what-is-ebpf' },
              { label: 'Tutorial', to: '/learn/tutorial/setup' },
            ],
          },
          {
            title: 'Reference',
            items: [
              { label: 'What does not work yet', to: '/guide/overview#what-does-not-work-yet' },
              { label: 'API reference', to: '/api' },
              { label: 'Availability by kernel', to: '/availability' },
              { label: 'Blog', to: '/blog' },
            ],
          },
          {
            title: 'Project',
            items: [
              { label: 'GitHub', href: 'https://github.com/aarani/nBPF' },
              { label: 'Releases and changelog', href: 'https://github.com/aarani/nBPF/releases' },
              { label: 'NuGet', href: 'https://www.nuget.org/packages/Nbpf.Core' },
              { label: 'docs.ebpf.io', href: 'https://docs.ebpf.io' },
              { label: 'Credits', to: '/learn/credits' },
            ],
          },
        ],
        copyright: 'Copyright © 2026 Afshin Arani. GPL-2.0-only; the kernel structures (Nbpf.Kernel.Types) are derived from the Linux kernel, which is GPL-2.0.',
      },
      prism: {
        theme: prismThemes.github,
        darkTheme: prismThemes.dracula,
        additionalLanguages: ['csharp', 'bash', 'diff'],
      },
    }),
};

export default config;
