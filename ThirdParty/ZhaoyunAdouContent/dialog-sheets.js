/* Keep the original dialog owner and action callbacks when presenting its contents on a phone. */
(() => {
  'use strict';
  const I = window.__XanaduZhaoyunInternals;
  const openSheets = new WeakMap();

  function element(tag, text, className) {
    const node = document.createElement(tag);
    if (text) node.textContent = text;
    if (className) node.className = className;
    return node;
  }
  const descriptions = {
    NoticeDialog: '玩法说明', WeaponIntroDialog: '武器介绍', WeaponResetTipDialog: '赛季武器重置',
    NewSeasonDialog: '赛季结算', NewWeaponDialog: '新武器', RankRewardDialog: '昨日段位奖励',
    RecycleWeaponDialog: '回收武器', PauseDialog: '对局暂停', SmoothModeTipDialog: '流畅模式',
  };

  // The game can rotate its Laya canvas independently of the DOM. Some mobile
  // viewports then recognize the touch pan without advancing the overflow element.
  // Keep native scrolling when it advances and take over a stalled vertical drag.
  function supportReadingScroll(body) {
    let start, moving = false, native = false;
    body.addEventListener('touchstart', event => {
      moving = native = false;
      const touch = event.touches[0];
      start = event.touches.length === 1 && body.scrollHeight > body.clientHeight + 1 ?
        {x:touch.clientX, y:touch.clientY, top:body.scrollTop} : null;
    }, {passive:true});
    body.addEventListener('touchmove', event => {
      if (!start || native || event.touches.length !== 1) return;
      if (!moving && Math.abs(body.scrollTop-start.top) > 1) { native = true; return; }
      const touch = event.touches[0], distance = start.y-touch.clientY;
      if (!moving && (Math.abs(distance)<6 || Math.abs(distance)<=Math.abs(touch.clientX-start.x))) return;
      moving = true;
      if (event.cancelable) event.preventDefault();
      body.scrollTop = start.top + distance;
    }, {passive:false});
    body.addEventListener('click', event => {
      if (moving && event.detail) { event.preventDefault(); event.stopPropagation(); }
    }, true);
    body.addEventListener('touchcancel', () => { start = null; });
  }

  function mountReading(scene, name, args, cancel) {
    const layer = element('div', '', 'xy-dialog xy-sheet xanadu-local-panel xanadu-settings xanadu-reading');
    const surface = element('section');
    surface.setAttribute('role', 'dialog');
    surface.setAttribute('aria-modal', 'true');
    const title = element('h2', descriptions[name]);
    const body = element('div', '', 'xanadu-setting-options');
    supportReadingScroll(body);
    const actions = element('div', '', 'xy-action-group xy-action-stack');
    const send = node => node.event(Laya.Event.CLICK, new Laya.Event());
    const game = I.DataMgr.instance();
    let update, frame;
    const paragraph = text => body.append(element('p', text));
    function metric(parent, label, value) {
      const cell = element('dd', String(value));
      parent.append(element('dt', label), cell);
      return cell;
    }
    function table() {
      const node = element('dl');
      body.append(node);
      return node;
    }
    function button(text, target, primary) {
      const node = element('button', text, primary ? 'xy-primary' : 'xy-secondary');
      node.type = 'button';
      node.onclick = () => target ? send(target) : cancel();
      actions.append(node);
      return node;
    }
    switch (name) {
    case 'NoticeDialog': {
      const [heading, ...parts] = scene.noticeTxt.text.trim().split(/\n\s*\n/);
      title.textContent = heading;
      parts.forEach(paragraph);
      button('已阅', scene.okBtn);
      break;
    }
    case 'WeaponIntroDialog': {
      title.textContent = scene.weaponName.text;
      paragraph(scene.weaponIntroTxt.text);
      const stats = table();
      metric(stats, '品质', game.wy.sr[game.wy.my.get(args.weaponId).rarity]);
      metric(stats, '攻击力', scene.attTxt.text);
      button('完成', scene.xBtn);
      break;
    }
    case 'SmoothModeTipDialog':
      paragraph(scene.tipTxt.text);
      button('开启', scene.confirmBtn, true);
      button('取消', scene.cancelBtn);
      break;
    case 'WeaponResetTipDialog':
      paragraph(scene.getChildByName('box').getChildByName('Text_1').text.trim());
      button('完成', scene.yesBtn);
      break;
    case 'NewWeaponDialog': {
      const weapons = table();
      for (const weapon of scene.Jit) metric(weapons, weapon.name || game.wy.my.get(weapon.weaponId).txt, '×' + weapon.count);
      button('收下', scene.getBtn, true);
      break;
    }
    case 'RankRewardDialog': {
      const rewards = table();
      metric(rewards, '昨日段位', scene.rank.text.trim() + ' · ' + scene.bestLevel + '星');
      metric(rewards, '金币', scene.goldTxt.text);
      button('领取奖励', scene.getBtn, true);
      break;
    }
    case 'NewSeasonDialog': {
      const stats = table(), rank = metric(stats, '段位', ''), stars = metric(stats, '星数', '');
      const next = button('继续', scene.skipBtn, true);
      update = () => {
        setText(title, scene.title.text || descriptions[name]);
        setText(rank, scene.rankTxt1.text);
        const filled = [scene.star0,scene.star1,scene.star2,scene.star3,scene.star4]
          .filter(star => star.visible && star.skin.endsWith('/star4.png'));
        setText(stars, scene.star5.visible ? scene.starNum.text.replace(/^X/, '') : String(filled.length));
        next.disabled = !scene.skipBtn.visible || scene.skipBtn.scaleX < .9;
        setText(next, scene.skipBtn.getChildAt(0).text || '继续');
      };
      break;
    }
    case 'PauseDialog': {
      for (const [heading, rewards] of [['对手战利品', game.Qf.gi], ['我的战利品', game.Qf.yi]]) {
        body.append(element('h3', heading));
        const loot = rewards.filter(entry => entry.fragmentNum > 0);
        if (!loot.length) paragraph('无');
        else {
          const items = table();
          for (const item of loot) metric(items, game.wy.my.get(item.weaponId).txt, '×' + item.fragmentNum);
        }
      }
      paragraph('胜利者可以拿走所有战利品，投降没有战利品。');
      button('继续对局', scene.noBtn, true);
      button('投降', scene.yesBtn);
      break;
    }
    case 'RecycleWeaponDialog': {
      paragraph('请选择要回收的品级');
      const checkboxes = [];
      for (const target of [scene.selectBg0, scene.selectBg1, scene.selectBg2]) {
        const row = element('label', '', 'xy-switch');
        const control = element('input', '', 'xy-switch-input');
        control.type = 'checkbox';
        control.setAttribute('role', 'switch');
        const label = element('span', '', 'xy-switch-label');
        row.append(label, control);
        body.append(row);
        control.onchange = () => send(target);
        checkboxes.push({control, target, label});
      }
      const prices = table(), balance = metric(prices, '当前金币', ''), refund = metric(prices, '回收可得', '');
      update = () => {
        for (const {control, target, label} of checkboxes) {
          control.checked = target.getChildByName('yes').visible;
          setText(label, target.getChildByName('Text').text + ' · ' + target.getChildByName('num').text);
        }
        setText(balance, scene.goldTxt.text);
        setText(refund, scene.goldNum.text);
      };
      button('一键回收', scene.getBtn, true);
      button('取消', scene.xBtn);
      break;
    }
    }
    function setText(node, text) {
      if (node.textContent !== text) node.textContent = text;
    }
    function refresh() {
      update();
      frame = requestAnimationFrame(refresh);
    }
    if (update) refresh();
    let completing = false;
    function close(done) {
      XanaduDialogs.finishSheet(layer, () => { completing = true; done(); });
    }
    openSheets.set(scene, {finish:done => completing ? done() : close(done)});
    XanaduDialogs.bindBackdrop(layer, cancel);
    surface.setAttribute('aria-label', title.textContent);
    let setReadingHeader;
    if (name === 'NoticeDialog' || name === 'WeaponIntroDialog') {
      const header = element('header');
      const dismiss = element('button', '×');
      dismiss.type = 'button';
      dismiss.setAttribute('aria-label', '关闭说明');
      dismiss.onclick = cancel;
      header.append(title, dismiss);
      surface.append(header);
      setReadingHeader = XanaduDialogs.readingHeader(dismiss, body);
    } else {
      surface.append(title);
    }
    surface.append(body, actions);
    layer.append(surface);
    layer.dataset.owner = name;
    const previous = scene.alpha;
    scene.alpha = 0;
    document.body.append(layer);
    setReadingHeader?.(true);
    actions.firstElementChild.focus({preventScroll:true});
    scene.once(Laya.Event.UNDISPLAY, scene, () => {
      openSheets.delete(scene);
      setReadingHeader?.(false);
      if (frame) cancelAnimationFrame(frame);
      XanaduDialogs.reset(layer);
      layer.remove();
      scene.alpha = previous;
    });
    return cancel;
  }

  // The deck uses the game's hit-tested character grid and both original tabs.
  // Keep it live inside a scrolling sheet, with room above the grid for its tabs.
  function mountDeck(scene, scrim, cancel) {
    const width = 460, height = 802, tabSpace = 172;
    const parent = scene.parent;
    const mode = Laya.stage.screenMode;
    Laya.stage.screenMode = Laya.Stage.SCREEN_NONE;
    Laya.stage.updateCanvasSize();
    const original = [];
    const content = new Laya.Box();
    content.size(scene.width, scene.height);
    for (let i = 0; i < scene.numChildren; i++) original.push(scene.getChildAt(i));
    const scrimVisible = scrim?.visible;
    if (scrim) scrim.visible = false;
    for (const child of original) if (child !== scrim) content.addChild(child);

    // Laya sums ancestor and child zIndex (the coin label, for example, adds
    // 58002 to its parent's 58000). Sibling order alone cannot shield that HUD.
    function highestLayer(node, parentLayer) {
      const layer = parentLayer + node.zIndex;
      let highest = layer;
      for (let i = 0; i < node.numChildren; i++) {
        const child = node.getChildAt(i);
        if (child.visible) highest = Math.max(highest, highestLayer(child, layer));
      }
      return highest;
    }
    let parentLayer = 0;
    for (let node = parent; node; node = node.parent) parentLayer += node.zIndex;
    const sheetLayer = highestLayer(Laya.stage, 0) - parentLayer + 1;
    const shade = new Laya.Box();
    shade.zIndex = sheetLayer;
    shade.bgColor = '#000000';
    shade.mouseEnabled = true;
    parent.addChildAt(shade, parent.getChildIndex(scene) + 1);
    const paper = new Laya.Sprite();
    paper.name = 'dialogSheetSurface';
    paper.zIndex = sheetLayer;
    paper.mouseEnabled = true;
    parent.addChildAt(paper, parent.getChildIndex(shade) + 1);
    const title = new Laya.Label('牌库与图鉴');
    title.color = '#173d35';
    title.bold = true;
    title.font = 'sans-serif';
    paper.addChild(title);
    const scroll = new Laya.Panel();
    paper.addChild(scroll);
    const drawing = new Laya.Box();
    scroll.addChild(drawing);
    drawing.addChild(content);
    const hit = element('div', '', 'xanadu-avatar-backdrop');
    hit.dataset.owner = 'DeckDialog';
    document.body.append(hit);
    const state = {progress:0, closing:false, frame:0};

    function paint(t) {
      state.progress = t;
      paper.y = shade.y + shade.height - paper.height * t;
      shade.alpha = .4 * t;
      const canvas = document.querySelector('canvas').getBoundingClientRect();
      const top = paper.localToGlobal(new Laya.Point()).y;
      hit.style.height = state.closing ? '100%' : Math.max(0, canvas.top + top * canvas.height / Laya.stage.height) + 'px';
    }
    function layout() {
      const first = parent.globalToLocal(new Laya.Point(0, 0));
      const last = parent.globalToLocal(new Laya.Point(Laya.stage.width, Laya.stage.height));
      shade.pos(first.x, first.y);
      shade.size(last.x-first.x, last.y-first.y);
      const scale = shade.width / innerWidth;
      const safe = getComputedStyle(document.body, '::before');
      const gutter = parseFloat(safe.marginLeft);
      const left = (gutter + parseFloat(safe.paddingLeft)) * scale;
      const right = (gutter + parseFloat(safe.paddingRight)) * scale;
      const bottom = Math.max(16, parseFloat(safe.paddingBottom) + 8) * scale;
      const header = 46 * scale;
      const size = Math.min(440 * scale, shade.width - left - right) / width;
      const readingHeight = Math.min(height * size, shade.height - (36 * scale) - header - bottom);
      paper.x = shade.x;
      paper.size(shade.width, header + readingHeight + bottom);
      paper.graphics.clear();
      paper.graphics.drawRoundRect(0, 0, paper.width, paper.height, 20*scale, 20*scale, 0, 0, '#f8f7f1');
      title.fontSize = Math.round(16*scale);
      title.pos(left, 14*scale);
      scroll.pos(left + (shade.width-left-right-width*size)/2, header);
      scroll.size(width * size, readingHeight);
      drawing.size(width * size, height * size);
      content.scale(size, size);
      content.pos(0, tabSpace*size);
      const type = height * size > readingHeight + 1 ? Laya.ScrollType.Vertical : Laya.ScrollType.None;
      if (scroll.scrollType !== type) scroll.scrollType = type;
      scroll.refresh();
      paint(state.progress);
    }
    state.paint = paint;
    const animate = (target, done) => window.XanaduGameSettings.animateSheet(state, target, done);
    function close(done) {
      if (state.closing) return;
      state.closing = true;
      paper.mouseEnabled = false;
      animate(0, done);
    }
    const dismiss = () => close(cancel);
    XanaduDialogs.bindBackdrop(hit, dismiss);
    openSheets.set(scene, {finish:done => state.closing && state.progress === 0 ? done() : close(done)});
    layout();
    window.XanaduGameSettings.formatCanvasDialog(paper);
    Laya.stage.on(Laya.Event.RESIZE, scene, layout);
    scene.once(Laya.Event.UNDISPLAY, scene, () => {
      cancelAnimationFrame(state.frame);
      openSheets.delete(scene);
      Laya.stage.off(Laya.Event.RESIZE, scene, layout);
      hit.remove();
      if (!scene.destroyed) {
        for (const child of original) if (!child.destroyed) scene.addChild(child);
        if (scrim) scrim.visible = scrimVisible;
      }
      paper.destroy();
      shade.destroy();
      Laya.stage.screenMode = mode;
      Laya.stage.updateCanvasSize();
    });
    animate(1);
    return dismiss;
  }
  function mount(scene, name, args, scrim, cancel) {
    if (descriptions[name])
      return mountReading(scene, name, args, cancel);
    if (name === 'DeckDialog') return mountDeck(scene, scrim, cancel);
    return null;
  }
  function finish(scene, done) {
    const sheet = openSheets.get(scene);
    return sheet ? sheet.finish(done) : done();
  }
  window.XanaduGameDialogSheets = Object.freeze({mount, finish});
})();
