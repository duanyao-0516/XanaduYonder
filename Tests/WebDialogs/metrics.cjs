// Measure the rendered settings sheet inside the real game viewport.
const assert = require('node:assert/strict');

async function settingsMetrics(card, actionSelector, leftInset = 0, rightInset = 0) {
  const metrics = await card.evaluate((surface, selector) => {
    const row = surface.querySelector('.xy-switch');
    const label = row.querySelector('.xy-switch-label');
    const textBounds = document.createRange();
    textBounds.selectNodeContents(label);
    const track = row.querySelector('.switch-track, .xy-switch-input');
    const action = surface.querySelector(selector);
    const font = el => parseFloat(getComputedStyle(el).fontSize);
    const css = getComputedStyle(surface);
    const title = surface.querySelector('h2');
    function firstGlyphX(element) {
      const node = document.createTreeWalker(element, NodeFilter.SHOW_TEXT).nextNode();
      const range = document.createRange();
      range.setStart(node,0);
      range.setEnd(node,1);
      return range.getBoundingClientRect().left;
    }
    const column = firstGlyphX(title);
    const readingOffsets = [...surface.querySelectorAll('h3,p')]
      .filter(element => element.textContent.trim() && element.getClientRects().length)
      .map(element => ({text:element.textContent.trim(), offset:firstGlyphX(element) - column}));
    return {
      width: window.innerWidth, height: window.innerHeight,
      left: parseFloat(css.paddingLeft), right: parseFloat(css.paddingRight),
      readingOffsets, heading: font(title), label: font(label), action: font(action),
      rowHeight: row.getBoundingClientRect().height, actionHeight: action.getBoundingClientRect().height,
      switchGap: track.getBoundingClientRect().left - textBounds.getBoundingClientRect().right
    };
  }, actionSelector);
  const {width,height} = metrics;
  const gutter = width >= 480 && width > height ? 24 : width >= 360 ? 20 : 16;
  assert(metrics.readingOffsets.length > 0, 'missing visible reading text');
  for (const item of metrics.readingOffsets)
    assert(Math.abs(item.offset) <= 2, item.text + ' is displaced from the heading by ' + item.offset + 'px');
  assert.equal(metrics.heading,16);
  assert.equal(metrics.label,14);
  assert.equal(metrics.action,14);
  assert.equal(metrics.left,Math.max(gutter+leftInset,(width-800)/2));
  assert.equal(metrics.right,Math.max(gutter+rightInset,(width-800)/2));
  assert(metrics.rowHeight >= 44 && metrics.actionHeight >= 44);
  assert(metrics.switchGap >= 0 && metrics.switchGap <= 14, 'label and switch must stay together');
  return metrics;
}
// Send native touch input through Chromium's compositor, as a finger drag would.
async function swipeSettings(page, scroller) {
  // Measure the touch path on the settled card. During entry these points move relative to the window.
  await scroller.evaluate(node => Promise.all((node.closest('.xy-sheet')?.firstElementChild?.getAnimations() || [])
    .map(animation => animation.finished)));
  const {height, overflow, offset, top, left, width} = await scroller.evaluate(node => {
    node.scrollTop = 0;
    const rect = node.getBoundingClientRect();
    return {height:rect.height, overflow:node.scrollHeight-node.clientHeight, offset:node.scrollTop,
      top:rect.top, left:rect.left, width:rect.width};
  });
  assert(overflow > 1 && height > 26, 'missing usable scrolling area: ' + JSON.stringify({height,overflow,offset,top}));
  await swipeUp(page,left+width*.32,top+height*.8,height*.6);
  const handle = await scroller.elementHandle();
  await page.waitForFunction(({node, offset}) => node.scrollTop > offset+1, {node:handle,offset}, {timeout:3000});
  return await scroller.evaluate(node => node.scrollTop);
}

async function swipeUp(page, x, start, travel) {
  const session = await page.context().newCDPSession(page);
  try {
    await session.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x,y:start}]});
    for (let step = 1; step <= 8; step++) {
      await session.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x,y:start-travel*step/8}]});
      await page.waitForTimeout(18);
    }
    await session.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  } finally {
    await session.detach();
  }
}

async function readingSheet(card, firstLine, {requireReadingHeader = false} = {}) {
  await card.evaluate(node=>Promise.all(node.getAnimations().map(animation=>animation.finished)));
  await card.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done))));
  const metrics = await card.evaluate((node, selector) => {
    const heading=node.querySelector('h2'), text=node.querySelector(selector);
    function left(element) {
      const glyph=document.createRange();
      const first=document.createTreeWalker(element,NodeFilter.SHOW_TEXT).nextNode();
      glyph.setStart(first,0);glyph.setEnd(first,1);return glyph.getBoundingClientRect().left;
    }
    const bounds=node.getBoundingClientRect(), css=getComputedStyle(node);
    const header=heading.closest('.xy-reading-header');
    let close;
    if (header) {
      const scroller=header.nextElementSibling, button=header.querySelector('button');
      const box=button.getBoundingClientRect(), headingBox=heading.getBoundingClientRect();
      const icon=getComputedStyle(button,'::after');
      close={overflow:scroller.scrollHeight>scroller.clientHeight+1, visible:box.width>0,
        width:box.width,height:box.height, right:box.right-parseFloat(icon.insetInlineEnd)-scroller.getBoundingClientRect().right,
        center:(box.top+box.bottom-headingBox.top-headingBox.bottom)/2,
        iconSize:icon.width, iconRight:icon.insetInlineEnd};
    }
    return {close,width:innerWidth,height:innerHeight,left:bounds.left,right:bounds.right,bottom:bounds.bottom,
      top:bounds.top,radius:css.borderTopLeftRadius,base:css.borderBottomLeftRadius,
      titlePx:parseFloat(getComputedStyle(heading).fontSize),heading:left(heading),content:left(text)};
  },firstLine);
  assert(Math.abs(metrics.left)<1 && Math.abs(metrics.right-metrics.width)<1 && Math.abs(metrics.bottom-metrics.height)<1,
    'reading sheet must reach both sides and the bottom');
  assert(metrics.top>=35 && metrics.radius==='20px' && metrics.base==='0px');
  assert.equal(metrics.titlePx,16);
  assert(Math.abs(metrics.heading-metrics.content)<=1,'reading title and first content share the leading edge');
  if (requireReadingHeader) assert(metrics.close, "game guide requires the shared reading header");
  if (metrics.close) {
    const close=metrics.close;
    assert.equal(close.visible,close.overflow,'show the header close button only for a scrolling guide');
    if (close.visible) {
      assert(close.width>=44 && close.height>=44);
      assert(Math.abs(close.right)<=1 && Math.abs(close.center)<=1,'close icon and text column: '+JSON.stringify(close));
      assert.equal(close.iconSize,'24px');
    }
  }
  return metrics;
}
// Resizing a WebGL game can leave the compositor one frame behind its DOM geometry.
// Verify the pixels at both bottom corners before keeping a mobile sheet screenshot.
async function captureSheet(card, destination, surfaceColor) {
  const fs=require('node:fs');
  const page=card.page();
  for (let attempt=0; attempt<8; attempt++) {
    await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
    const png=await page.screenshot();
    const matches=await card.evaluate(async (element,{data,surfaceColor})=>{
      const bytes=Uint8Array.from(atob(data),ch=>ch.charCodeAt(0));
      const bitmap=await createImageBitmap(new Blob([bytes],{type:'image/png'}));
      const canvas=document.createElement('canvas');
      canvas.width=bitmap.width; canvas.height=bitmap.height;
      const ctx=canvas.getContext('2d',{willReadFrequently:true});ctx.drawImage(bitmap,0,0);
      const expected=surfaceColor || getComputedStyle(element).backgroundColor.match(/\d+/g).map(Number);
      const ok=[2,bitmap.width-3].every(x=>{
        const pixel=ctx.getImageData(x,bitmap.height-3,1,1).data;
        return expected.slice(0,3).every((value,index)=>Math.abs(value-pixel[index])<=2);
      });
      bitmap.close();return ok;
    },{data:png.toString('base64'),surfaceColor});
    if (matches) {fs.writeFileSync(destination,png);return;}
  }
  throw new Error('Rendered sheet did not cover the bottom corners: '+destination);
}
module.exports = { settingsMetrics, swipeSettings, swipeUp, readingSheet, captureSheet };
