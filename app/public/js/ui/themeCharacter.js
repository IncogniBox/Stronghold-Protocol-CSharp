// The official funds-card character (theme.json `character`) on `.funds__char`.
// An image is a picture. A Spine of an installed official pack reuses the battle loader (Spine 3.8, pixi-spine); one
// of an imported pack is built from its bytes (themeSpine.js, §37.232). Idle loops, and a theme voice line plays the
// clip named in `anims.voice`. No character leaves today's box.

import { ensurePixi } from '../render/app/pixi.js';
import { bindThemeCharacterVoice, onThemeCues } from '../uiTheme.js';
import { characterAnimName, characterIdleName } from '../../../shared/uiTheme.js';

let mountGen = 0;
/** The function last handed to bindThemeCharacterVoice. The funds card and ShopSpineView share mountGen. */
let voiceMountHandler = null;

/** Clip names on a pixi-spine actor. */
export function spineClipNames(actor) {
  const list = actor?.spineData?.animations || actor?.skeleton?.data?.animations || [];
  return new Set(list.map((anim) => anim?.name).filter(Boolean));
}

/**
 * Idle loop: the pack's idle name, else Default, else the skeleton's first clip.
 * @returns {boolean} whether a clip was set
 */
export function playThemeCharacterIdle(actor, character, { isDead } = {}) {
  if (!actor || (typeof isDead === 'function' && isDead())) return false;
  const names = spineClipNames(actor);
  const idleName = characterIdleName(character);
  const name = names.has(idleName) ? idleName : (names.has('Default') ? 'Default' : [...names][0]);
  if (!name) return false;
  try {
    actor.state.setAnimation(0, name, true);
    return true;
  } catch {
    return false;
  }
}

/**
 * The funds-card voice rule: `stem` null returns to idle; a mapped clip plays once, then idle.
 * `isPaused` is the canvas shop's parked pose (ShopSpineView). The DOM funds card does not pass it.
 * @returns {boolean} whether the actor was told to change clip
 */
export function playThemeCharacterStem(actor, character, stem, hooks = {}) {
  const isDead = typeof hooks.isDead === 'function' ? hooks.isDead : () => false;
  const isPaused = typeof hooks.isPaused === 'function' ? hooks.isPaused : () => false;
  const isCurrent = typeof hooks.isCurrent === 'function' ? hooks.isCurrent : () => true;
  if (!isCurrent() || !actor || isDead() || isPaused()) return false;
  if (!stem) return playThemeCharacterIdle(actor, character, { isDead });
  const idleName = characterIdleName(character);
  const name = characterAnimName(character, stem);
  const names = spineClipNames(actor);
  if (!name || !names.has(name)) return false;
  try {
    const track = actor.state.setAnimation(0, name, false);
    if (names.has(idleName)) actor.state.addAnimation(0, idleName, true, 0);
    if (track) {
      track.listener = {
        complete: () => {
          if (!isDead() && !isPaused() && isCurrent()) playThemeCharacterIdle(actor, character, { isDead });
        },
      };
    }
    return true;
  } catch {
    return false;
  }
}

/**
 * Register `onStem` as the theme-voice listener. The latest call answers. `release` unbinds only while
 * this call is still the latest, so disposing an older mount cannot clear a newer one.
 */
export function bindThemeCharacterMount(onStem) {
  const generation = ++mountGen;
  const wrapped = (stem) => {
    if (generation !== mountGen) return;
    onStem(stem);
  };
  voiceMountHandler = wrapped;
  bindThemeCharacterVoice(wrapped);
  return {
    generation,
    current: () => generation === mountGen,
    release() {
      if (generation !== mountGen) return false;
      bindThemeCharacterVoice(null);
      if (voiceMountHandler === wrapped) voiceMountHandler = null;
      return true;
    },
  };
}

/**
 * Deliver a stem to whichever mount bound last. Production playback goes through uiTheme.noteVoiceStem,
 * which calls the same function this registered.
 * @returns {boolean} whether a mount is listening
 */
export function dispatchThemeCharacterVoice(stem) {
  if (typeof voiceMountHandler !== 'function') return false;
  voiceMountHandler(stem);
  return true;
}

function animateStarLobby(P, app, actor, host, mode) {
  actor.autoUpdate = false;
  app.ticker.maxFPS = 30;
  const wheel = actor.skeleton.findBone('wheel');
  // Wheel pivot is the grip (460,752). The hub is at (220,651) in the 1254px atlas.
  const rotor = new P.Graphics();
  rotor.beginFill(0x122141).drawCircle(0, 0, 86).endFill();
  rotor.lineStyle(3, 0xe5b569).drawCircle(0, 0, 83);
  for (let i = 0; i < 6; i++) {
    const a = i * Math.PI / 3;
    const c = Math.cos(a), s = Math.sin(a);
    rotor.lineStyle(4, 0x482b26).beginFill(0xffda79)
      .drawPolygon([12*c-14*s,12*s+14*c,80*c-4*s,80*s+4*c,80*c+4*s,80*s-4*c,12*c+14*s,12*s-14*c]).endFill();
  }
  rotor.lineStyle(5, 0x925732).beginFill(0xffdf84).drawCircle(0, 0, 20).endFill();
  rotor.lineStyle(0).beginFill(0xfff6cf).drawCircle(-4, -5, 8).endFill();
  actor.addChild(rotor);
  let last = mode.current, next = 5, boost = 0, listen = true;
  const play = name => {
    const action = actor.state.setAnimation(1, name, false);
    action.mixDuration = .16;
    actor.state.addEmptyAnimation(1, .24, action.animation.duration);
    host.dataset.cue = name;
    boost = 1.5;
    next = 7.5;
  };
  const tick = () => {
    const dt = Math.min(.07, app.ticker.deltaMS / 1000);
    next -= dt;
    if (last !== mode.current) {
      last = mode.current;
      play(last === 'solo' ? 'Proud' : 'Weave');
    } else if (next <= 0) {
      play(listen ? 'Listen' : 'DrawThread');
      listen = !listen;
    }
    actor.update(dt);
    const m = wheel.matrix;
    rotor.position.set(m.tx - 240*m.a + 101*m.c, m.ty - 240*m.b + 101*m.d);
    boost = Math.max(0, boost - dt);
    rotor.rotation += dt * (.46 + 3.2 * Math.sin(Math.PI * boost / 1.5));
  };
  tick();
  app.ticker.add(tick);
  return () => {
    app.ticker.remove(tick);
    delete host.dataset.cue;
  };
}

function fitSpine(actor, app) {
  const viewW = Math.max(1, app.renderer.width / (app.renderer.resolution || 1));
  const viewH = Math.max(1, app.renderer.height / (app.renderer.resolution || 1));
  actor.position.set(0, 0);
  actor.scale.set(1);
  try { actor.update(0); } catch { /* the first pose can throw before a clip exists */ }
  const bounds = typeof actor.getLocalBounds === 'function' ? actor.getLocalBounds() : null;
  const bw = Math.max(1, bounds?.width || viewW);
  const bh = Math.max(1, bounds?.height || viewH);
  const scale = Math.min(viewW / bw, viewH / bh);
  actor.scale.set(scale);
  const originX = bounds ? bounds.x + bounds.width / 2 : 0;
  const originY = bounds ? bounds.y + bounds.height / 2 : 0;
  actor.x = viewW / 2 - originX * scale;
  actor.y = viewH / 2 - originY * scale;
}

/**
 * Mount into `host`. Returns a dispose function. A missing PIXI build leaves the host empty.
 * @param {HTMLElement} host
 * @param {{ imageUrl?: string, spine?: { skel: string, atlas: string, textures: string[], anims?: object }, anims?: { idle?: string, voice?: Record<string, string> } } | null} character
 * @param {{ voice?: boolean, still?: boolean, outcome?: string|null, watch?: { paused:boolean, leaks:number, boss:boolean } }} [opts]  voice false: a second copy (a 规程 banner's window, ui/prefab/view.js) that plays
 *   idle only and leaves the funds card's voice binding alone
 */
export function mountThemeCharacter(host, character, opts = {}) {
  if (!host || !character) return () => {};
  const voice = opts.voice !== false;
  const morphs = (voice || opts.watch) && character.key?.startsWith('pack:sleepless-star-window:') && character.spine?.blobs?.pages?.['morphs.png'];
  let placeholder = null;
  if (morphs) {
    placeholder = document.createElement('img');
    placeholder.className = 'funds__charimg';
    placeholder.alt = '';
    placeholder.src = morphs;
    placeholder.style.transform = 'scale(.91)';
    host.appendChild(placeholder);
  }
  let dead = false;
  let app = null;
  let actor = null;
  let releaseReactions = null;
  const lobbyTextures = new Set();
  const freeLobbyTextures = () => {
    for (const base of lobbyTextures) if (!base.destroyed) base.destroy();
    lobbyTextures.clear();
  };
  const idleName = characterIdleName(character);

  const playIdle = () => {
    playThemeCharacterIdle(actor, character, { isDead: () => dead });
  };

  // Latest voice-bound mount answers (shared with ShopSpineView). A voice-less copy does not take the binding.
  let binding = null;
  if (voice) {
    binding = bindThemeCharacterMount((stem) => {
      playThemeCharacterStem(actor, character, stem, {
        isDead: () => dead,
        isCurrent: () => !!(binding && binding.current()),
      });
    });
  }

  const dispose = () => {
    dead = true;
    releaseReactions?.();
    if (binding) {
      binding.release();
      binding = null;
    }
    if (app) {
      const view = app.view;
      try { app.destroy(true, { children: true, texture: false, baseTexture: false }); }
      catch { /* already destroyed */ }
      view?.remove?.();
      app = null;
    }
    actor = null;
    freeLobbyTextures();
    host.querySelector?.('.funds__charimg')?.remove();
  };

  if (character.imageUrl) {
    const img = document.createElement('img');
    img.className = 'funds__charimg';
    img.alt = '';
    img.draggable = false;
    img.src = character.imageUrl;
    host.appendChild(img);
    return dispose;
  }

  // validSpine (the battle loader's check) wants an `anims` record on the entry itself; the character keeps its own
  // `anims` beside `spine` (the default robot of the 规程 shop had none and drew nothing).
  const blobs = character.spine?.blobs || null;
  const entry = character.spine && !blobs ? { ...character.spine, anims: character.spine.anims || { idle: idleName } } : null;
  if (!entry && !blobs) return dispose;
  (async () => {
    try {
      let data;
      let P;
      if (blobs) {
        // an imported pack (§37.232): the model is built from its bytes, no request
        P = await ensurePixi();
        if (dead || !P?.spine?.Spine) return;
        const { loadSpineFromBlobs } = await import('../themeSpine.js');
        data = await loadSpineFromBlobs(blobs, P);
        if (opts.lobbyMode) {
          // Imported atlas pages are owned by this mount, including a late load after leaving the lobby.
          for (const skin of data.skins || []) {
            for (const slot of Object.values(skin.attachments || {})) {
              for (const attachment of Object.values(slot || {})) {
                const base = attachment?.region?.page?.baseTexture;
                if (base) lobbyTextures.add(base);
              }
            }
          }
          if (dead) return freeLobbyTextures();
        }
      } else {
        // assets.js loads lazily: a vanilla page's start does not import the asset store (test/ui/plugins-client.test.js)
        const { loadSpineData, validSpine } = await import('../assets.js');
        if (dead || !validSpine(entry)) return;
        P = await ensurePixi();
        if (dead || !P?.spine?.Spine) return;
        data = await loadSpineData(entry);
      }
      if (dead) return;
      const width = Math.max(1, Math.round(host.clientWidth || 108));
      const height = Math.max(1, Math.round(host.clientHeight || 116));
      app = new P.Application({
        width,
        height,
        backgroundAlpha: 0,
        resolution: opts.lobbyMode ? Math.min(3, 900 / Math.max(width, height)) : morphs ? 2 : Math.min(globalThis.devicePixelRatio || 1, 2),
        autoDensity: true,
      });
      const view = app.view;
      view.className = 'funds__charcanvas';
      view.style.width = '100%';
      view.style.height = '100%';
      view.style.pointerEvents = 'none';
      view.setAttribute('aria-hidden', 'true');
      actor = new P.spine.Spine(data);
      actor.autoUpdate = true;
      app.stage.addChild(actor);
      playIdle();
      fitSpine(actor, app);
      if (opts.lobbyMode) {
        const scale = actor.scale.x * .95;
        actor.scale.set(scale);
        actor.x = width / 2 + (actor.x - width / 2) * .95;
        actor.y = height / 2 + (actor.y - height / 2) * .95;
        releaseReactions = animateStarLobby(P, app, actor, host, opts.lobbyMode);
      } else if (morphs && spineClipNames(actor).has('Interact')) {
        actor.scale.set(actor.scale.x * .91);
        actor.y = height / 2 + (actor.y - height / 2) * .91;
        actor.x = width / 2 + (actor.x - width / 2) * .91;
        const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
        const signal = detail => window.dispatchEvent(new CustomEvent('star-window:portrait', { detail }));
        if (opts.watch) {
          // Run the battle copy on active time only. It has no voice or post-round cues.
          const watch = opts.watch;
          const names = spineClipNames(actor);
          actor.autoUpdate = false;
          let peak = watch.leaks, next = 2.4, thread = false, lock = 0;
          const tick = () => {
            if (dead || watch.paused || opts.still || reduced.matches) return;
            const dt = Math.min(.08, app.ticker.deltaMS / 1000);
            next -= dt;
            lock -= dt;
            const alarm = watch.leaks > peak;
            if (alarm || next <= 0) {
              peak = Math.max(peak, watch.leaks);
              const name = alarm ? 'Alert' : thread ? 'DrawThread' : 'Listen';
              if (!alarm) thread = !thread;
              next = alarm ? 4.2 : watch.boss ? 4.6 : 6.1;
              if ((lock <= 0 || (alarm && host.dataset.cue !== 'Alert')) && names.has(name)) {
                const action = actor.state.setAnimation(1, name, false);
                action.mixDuration = .12;
                actor.state.addEmptyAnimation(1, .2, action.animation.duration);
                host.dataset.cue = name;
                lock = action.animation.duration;
                if (name !== 'Listen') signal(alarm ? 'alert' : 'thread');
              }
            }
            if (lock <= 0 && host.dataset.cue) delete host.dataset.cue;
            actor.update(dt);
          };
          app.ticker.add(tick);
          releaseReactions = () => app.ticker.remove(tick);
        } else {
          const sync = () => {
            actor.autoUpdate = !(opts.still || reduced.matches);
            if (!actor.autoUpdate) {
              actor.state.clearTracks();
              actor.skeleton.setToSetupPose();
              playIdle();
              actor.update(0);
            }
          };
          const react = name => {
            if (dead || !actor.autoUpdate || !binding?.current() || !spineClipNames(actor).has(name)) return;
            const entry = actor.state.setAnimation(1, name, false);
            entry.mixDuration = .12;
            actor.state.addEmptyAnimation(1, .18, entry.animation.duration);
            return true;
          };
          const tap = () => {
            const current = actor.state.getCurrent(1);
            if (current && (['Pout', 'Proud'].includes(current.animation.name) ||
                (current.animation.name === 'Interact' && current.trackTime < .25))) return;
            if (react('Interact')) signal('tap');
          };
          const weave = () => react('Weave');
          const unsubscribe = onThemeCues(cues => {
            if (cues.some(cue => ['AUTOCHESS_MERGE_TRIPLE','AUTOCHESS_SHOP_UPGRADE'].includes(cue))) react('Proud');
            else if (cues.some(cue => ['AUTOCHESS_FREEZE','AUTOCHESS_ALLIANCE_LEVEL'].includes(cue))) react('Weave');
          });
          host.addEventListener('click', tap);
          window.addEventListener('star-window:spindle', weave);
          reduced.addEventListener('change', sync);
          // Wait for the actual plate to leave. A manual interaction takes precedence.
          const reel = () => {
            if (host.closest('.gm')?.querySelector('.rdialog,.mpop--round')) return;
            app.ticker.remove(reel);
            if (!actor.state.getCurrent(1) && react('Reel')) host.dataset.starReturn = opts.outcome;
          };
          releaseReactions = () => {
            unsubscribe();
            app.ticker.remove(reel);
            delete host.dataset.starReturn;
            host.removeEventListener('click', tap);
            window.removeEventListener('star-window:spindle', weave);
            reduced.removeEventListener('change', sync);
          };
          sync();
          if (opts.outcome && actor.autoUpdate) app.ticker.add(reel);
        }
      }
      placeholder?.remove();
      host.appendChild(view);
    } catch (error) {
      if (!dead) console.warn('[theme-character] Unable to mount portrait', error);
      if (opts.lobbyMode && !dead) dispose();
    }
  })();
  return dispose;
}
