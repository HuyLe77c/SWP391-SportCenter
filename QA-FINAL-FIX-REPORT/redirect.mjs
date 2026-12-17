// Keep previous QA evidence immutable. Only redirect Playwright screenshot destinations.
import { registerHooks } from 'node:module';
registerHooks({
  load(url, context, next) {
    const result = next(url, context);
    if (!/QA-RECHECK-7026\/(expired|repurchase)\.mjs$/.test(url)) return result;
    const prefix = process.env.QA_BEFORE === '1' ? 'before-' : '';
    const source = result.source.toString().replace("screenshot({path:'QA-RECHECK-7026/",
      "screenshot({path:'QA-FINAL-FIX-REPORT/" + prefix);
    if (source.includes("screenshot({path:'QA-RECHECK-7026/")) throw Error('Unredirected screenshot');
    return {...result, source};
  },
});
