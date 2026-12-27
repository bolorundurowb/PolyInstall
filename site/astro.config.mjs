import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import navigation from './navigation.json' with { type: 'json' };
export default defineConfig({
  site: 'https://bolorundurowb.github.io',
  base: '/PolyInstall/',
  trailingSlash: 'always',
  integrations: [starlight({
    title: 'PolyInstall',
    description: 'Learn to build and distribute cross-platform installers with PolyInstall.',
    logo: {src: './src/logo.png'},
    social: [{icon:'github',label:'GitHub',href:'https://github.com/bolorundurowb/PolyInstall'}],
    sidebar: navigation, components:{SocialIcons:'./src/components/VersionSelect.astro',PageTitle:'./src/components/PageTitle.astro'}, defaultLocale:'root', locales:{root:{label:'English',lang:'en-NG'}},
    customCss:['./src/styles/docs.css'],
    head:[{tag:'script',attrs:{src:'/PolyInstall/assets/legacy-links.js',defer:true}}],
    editLink:{baseUrl:'https://github.com/bolorundurowb/PolyInstall/edit/gh-pages/site/'},
    lastUpdated:true,
  })],
});


