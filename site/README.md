# Documentation development

The site uses Astro Starlight with static HTML committed at the root of the gh-pages branch for GitHub Pages. Edit the Markdown and MDX files under site/src/content/docs, update navigation.json for new pages, and retain existing URL anchors through public/assets/legacy-links.js.

From the site directory:

```bash
npm ci
npm run build
npm run check:links
npm run preview
```

For browser tests, install Chromium with npx playwright install chromium, or set CHROME_PATH to an existing Chromium-based browser executable. Then run npm run test:browser. The test suite serves the static build locally and checks desktop, mobile and narrow-mobile navigation, search, platform tabs, clipboard controls and layout overflow. Screenshots are stored in validation/screenshots.

The published schema is in public/schema/v1.json. Copy the generated schema from the product repository whenever manifest models change.

Validate complete examples using the release CLI and the example input folders described in the documentation. For host-specific examples, build using the matching host and stubs.

To deploy, copy the contents of site/dist into the gh-pages root, including the _astro and pagefind directories. Keep the .nojekyll marker so GitHub Pages can serve those assets. Commit the source changes and generated site together. Verify the Pages deployment and the published schema URL.
