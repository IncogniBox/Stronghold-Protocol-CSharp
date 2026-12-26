// accountPanel.js — 账号中心界面（标题页 / 大厅的入口按钮 + 登录注册 / 资料 / 改密 / 云存档 / 战绩）。
//
// 入口按钮自带弹窗状态：放一个 <AccountButton /> 即可（title.js、lobby.js）。账号服务可选：未登录时一切照旧，
// 玩家仍用匿名代号游玩；登录后代号由账号资料决定（标题页的代号框会锁定并给出说明）。

import { useEffect, useRef, useState } from '../../vendor/hooks.module.js';
import { html, Modal, Button, TextField, Tabs, MicroLabel, Icon, AvatarFrame, Spinner, confirmDialog } from './components.js';
import { toast } from './toasts.js';
import { t } from '../../../shared/i18n.js';
import {
  accountStore, useAccount, register, login, logout, updateProfile, changePassword,
  loadRecords, pushPrefs, downloadCloudPrefs, accountErrorText, loadAvatarQueue, reviewAvatar,
} from '../account.js';

function fmtTime(ms) {
  const d = new Date(Number(ms) || 0);
  if (!Number.isFinite(d.getTime())) return '—';
  const p = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}`;
}

function fmtDuration(ms) {
  const s = Math.max(0, Math.round((Number(ms) || 0) / 1000));
  const m = Math.floor(s / 60);
  return `${m}:${String(s % 60).padStart(2, '0')}`;
}

const DIFF_NAMES = { FUNNY: '轻松', NORMAL: '标准', HARD: '困难', ABYSS: '深渊' };
const MODE_NAMES = { solo: '独立模拟', coop: '联合模拟' };

// ---- 入口按钮 -------------------------------------------------------------------------------------

/** 打开账号中心弹窗（根部 <AccountHost /> 渲染）。 */
export function openAccountPanel() {
  accountStore.set({ panelOpen: true });
}

/** 关闭账号中心弹窗。 */
export function closeAccountPanel() {
  accountStore.set({ panelOpen: false });
}

/**
 * 标题页 / 大厅的账号入口：显示「账号」或已登录代号 / 头像，点击打开账号中心弹窗。
 * 弹窗本体挂在 App 根部的 <AccountHost />（避免被标题屏 / 顶栏的层叠上下文压在下面）。
 * @param {{ variant?: string, size?: string, class?: string, square?: boolean }} props
 */
export function AccountButton({ variant = 'ghost', size = 'sm', class: cls, square = false }) {
  const acc = useAccount();
  const info = acc.info;
  return html`<span class="account-entry-wrap">
    <${Button} variant=${variant} size=${size} icon="user" square=${square}
      class=${`account-entry${info ? ' is-in' : ''} ${cls || ''}`} data-testid="account-entry"
      title=${info ? t('账号中心：{name}', { name: info.name || info.username }) : t('登录 / 注册账号')}
      onClick=${openAccountPanel}>
      ${square ? null : (info
        ? html`<span class="account-entry__name">${info.avatar ? html`<img class="account-entry__avatar" src=${info.avatar} alt="" />` : null}${info.name || info.username}</span>`
        : t('账号'))}
    <//>
  </span>`;
}

// ---- 弹窗 -----------------------------------------------------------------------------------------

/** 账号中心内容本体（未登录：登录/注册；已登录：资料/头像/改密/云存档/战绩）。可嵌在其它窗口里。 */
export function AccountCenterBody({ onClose }) {
  const acc = useAccount();
  return acc.info ? html`<${SignedIn} acc=${acc} onClose=${onClose} />` : html`<${SignedOut} onClose=${onClose} />`;
}

export function AccountModal({ open, onClose }) {
  return html`<${Modal} open=${open} onClose=${onClose} title=${t('账号中心')} micro="ACCOUNT CENTER"
      width="min(680px, 94vw)" closeX=${true} class="account-modal">
    <${AccountCenterBody} onClose=${onClose} />
  <//>`;
}

/** 账号中心弹窗宿主：App 根部挂一份，层级与其它全局弹窗一致。 */
export function AccountHost() {
  const acc = useAccount();
  return html`<${AccountModal} open=${acc.panelOpen === true} onClose=${closeAccountPanel} />`;
}

function SignedOut({ onClose }) {
  const [tab, setTab] = useState('login');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  const switchTab = (id) => { setTab(id); setError(''); };

  const submit = async () => {
    if (busy) return;
    setError('');
    if (!username.trim()) { setError(t('请输入用户名')); return; }
    if (!password) { setError(t('请输入密码')); return; }
    if (tab === 'register' && password.length < 8) { setError(t('密码至少 8 位，且不能含控制字符')); return; }
    setBusy(true);
    try {
      const acct = tab === 'register' ? await register(username.trim(), password, name) : await login(username.trim(), password);
      toast(t('已登录账号：{name}', { name: acct.name || acct.username }), 'success');
      onClose?.();
    } catch (err) {
      setError(accountErrorText(err));
    } finally {
      setBusy(false);
    }
  };

  return html`<div class="account-auth">
    <p class="account-note">${t('登录账号后，你的游戏内代号、头像、云存档与对局战绩会跟随账号。不登录也可以按原来的匿名代号游玩。')}</p>
    <${Tabs} items=${[{ id: 'login', label: t('登录') }, { id: 'register', label: t('注册') }]} value=${tab} onChange=${switchTab} />
    <div class="account-form">
      <${TextField} label=${t('用户名')} micro="USERNAME" value=${username} onInput=${setUsername} maxLength=${24}
        placeholder=${t('3–24 位字母、数字、下划线或连字符')} autoFocus=${true} modalFocus=${true} icon="user" />
      <${TextField} label=${t('密码')} micro="PASSWORD" type="password" value=${password} onInput=${setPassword}
        maxLength=${64} placeholder=${tab === 'register' ? t('至少 8 位，不能含控制字符') : t('输入密码')}
        onEnter=${submit} icon="key" />
      ${tab === 'register' ? html`<${TextField} label=${t('游戏内代号（可选）')} micro="CALLSIGN" value=${name} onInput=${setName}
        maxLength=${12} placeholder=${t('默认使用用户名，注册后可在账号中心修改')} onEnter=${submit} icon="edit" />` : null}
      ${error ? html`<div class="account-error" role="alert">${error}</div>` : null}
      <${Button} variant="primary" size="lg" block=${true} loading=${busy} onClick=${submit}>
        ${tab === 'register' ? t('注册并登录') : t('登录')}
      <//>
    </div>
  </div>`;
}

// ---- 头像手动裁剪 --------------------------------------------------------------------------------
const CROP_VIEW = 176;

const cropScale = (w, h, z) => Math.max(CROP_VIEW / w, CROP_VIEW / h) * z;
const centeredCrop = (w, h, z) => {
  const s = cropScale(w, h, z);
  return { x: (CROP_VIEW - w * s) / 2, y: (CROP_VIEW - h * s) / 2 };
};

/** 手动裁剪头像：拖动平移、滑块 / 按钮缩放，确认后输出 128×128 JPEG data URL。 */
function AvatarCropper({ src, imgW, imgH, busy, onCancel, onConfirm }) {
  const [zoom, setZoom] = useState(1);
  const [pos, setPos] = useState(() => centeredCrop(imgW, imgH, 1));
  const imgRef = useRef(null);
  const dragRef = useRef(null);

  const clamp = (p, z) => {
    const s = cropScale(imgW, imgH, z);
    const w = imgW * s, h = imgH * s;
    return {
      x: Math.min(0, Math.max(Math.min(0, CROP_VIEW - w), p.x)),
      y: Math.min(0, Math.max(Math.min(0, CROP_VIEW - h), p.y)),
    };
  };
  const onPointerDown = (e) => {
    if (busy) return;
    e.preventDefault();
    e.currentTarget.setPointerCapture?.(e.pointerId);
    dragRef.current = { id: e.pointerId, sx: e.clientX, sy: e.clientY, ox: pos.x, oy: pos.y };
  };
  const onPointerMove = (e) => {
    const d = dragRef.current;
    if (!d || d.id !== e.pointerId) return;
    setPos(clamp({ x: d.ox + (e.clientX - d.sx), y: d.oy + (e.clientY - d.sy) }, zoom));
  };
  const onPointerUp = (e) => {
    if (dragRef.current?.id === e.pointerId) dragRef.current = null;
  };
  const setZoomKeepCenter = (next) => {
    const z = Math.min(4, Math.max(1, Number(next) || 1));
    const s0 = cropScale(imgW, imgH, zoom);
    const s1 = cropScale(imgW, imgH, z);
    const cx = (CROP_VIEW / 2 - pos.x) / s0;
    const cy = (CROP_VIEW / 2 - pos.y) / s0;
    setZoom(z);
    setPos(clamp({ x: CROP_VIEW / 2 - cx * s1, y: CROP_VIEW / 2 - cy * s1 }, z));
  };
  const confirm = () => {
    if (busy) return;
    const img = imgRef.current;
    if (!img || !img.complete || !img.naturalWidth) { toast(t('图片还没加载完成，请稍候'), 'warn'); return; }
    try {
      const S = 128;
      const canvas = document.createElement('canvas');
      canvas.width = S; canvas.height = S;
      const ctx = canvas.getContext('2d');
      ctx.fillStyle = '#0c0f0e';
      ctx.fillRect(0, 0, S, S);
      const s = cropScale(imgW, imgH, zoom);
      ctx.drawImage(img, -pos.x / s, -pos.y / s, CROP_VIEW / s, CROP_VIEW / s, 0, 0, S, S);
      onConfirm?.(canvas.toDataURL('image/jpeg', 0.88));
    } catch {
      toast(t('头像处理失败'), 'error');
    }
  };

  const s = cropScale(imgW, imgH, zoom);
  const style = `width:${imgW * s}px;height:${imgH * s}px;left:${pos.x}px;top:${pos.y}px;`;
  return html`<div class="account-crop">
    <div class="account-crop__stage" onPointerDown=${onPointerDown} onPointerMove=${onPointerMove}
      onPointerUp=${onPointerUp} onPointerCancel=${onPointerUp} title=${t('拖动图片调整位置')}>
      <img ref=${imgRef} src=${src} alt="" draggable=${false} style=${style} />
      <span class="account-crop__corner account-crop__corner--tl" aria-hidden="true"></span>
      <span class="account-crop__corner account-crop__corner--tr" aria-hidden="true"></span>
      <span class="account-crop__corner account-crop__corner--bl" aria-hidden="true"></span>
      <span class="account-crop__corner account-crop__corner--br" aria-hidden="true"></span>
    </div>
    <div class="account-crop__side">
      <div class="account-crop__label">${t('拖动图片调整位置，滑动或用按钮缩放')}</div>
      <div class="account-crop__zoom">
        <${Button} variant="ghost" size="sm" onClick=${() => setZoomKeepCenter(zoom - 0.2)} disabled=${zoom <= 1}>${t('缩小')}<//>
        <input type="range" min="1" max="4" step="0.01" value=${zoom}
          onInput=${(e) => setZoomKeepCenter(e.currentTarget.value)} aria-label=${t('缩放')} />
        <${Button} variant="ghost" size="sm" onClick=${() => setZoomKeepCenter(zoom + 0.2)} disabled=${zoom >= 4}>${t('放大')}<//>
      </div>
      <div class="account-crop__actions">
        <${Button} variant="primary" size="sm" loading=${busy} onClick=${confirm}>${t('确认并提交审核')}<//>
        <${Button} variant="ghost" size="sm" onClick=${onCancel} disabled=${busy}>${t('取消')}<//>
      </div>
      <div class="account-hint">${t('头像需经管理员审核通过后才会对所有玩家显示，通过前仅你自己可见。')}</div>
    </div>
  </div>`;
}

function SignedIn({ acc, onClose }) {
  const info = acc.info;
  const [name, setName] = useState(info.name || '');
  const [savingName, setSavingName] = useState(false);
  const [savingAvatar, setSavingAvatar] = useState(false);
  const [crop, setCrop] = useState(null); // { url, w, h }
  const fileRef = useRef(null);
  const [curPw, setCurPw] = useState('');
  const [newPw, setNewPw] = useState('');
  const [pwBusy, setPwBusy] = useState(false);
  const [recordsBusy, setRecordsBusy] = useState(false);
  const [cloudBusy, setCloudBusy] = useState('');
  const [reviewItems, setReviewItems] = useState(null);
  const [reviewBusy, setReviewBusy] = useState('');
  const [reviewError, setReviewError] = useState('');

  useEffect(() => { setName(info.name || ''); }, [info.id, info.name]);
  useEffect(() => {
    if (acc.records == null) loadRecords().catch(() => {});
  }, []);

  const refreshReview = async () => {
    setReviewBusy('list');
    try {
      const list = await loadAvatarQueue();
      setReviewItems(list);
      setReviewError('');
    } catch (err) {
      setReviewError(accountErrorText(err));
    } finally { setReviewBusy(''); }
  };
  useEffect(() => {
    if (info.admin) refreshReview();
  }, [info.admin]);

  const doReview = async (item, action) => {
    if (reviewBusy) return;
    setReviewBusy(item.accountId);
    try {
      await reviewAvatar(item.accountId, action);
      setReviewItems((list) => (Array.isArray(list) ? list.filter((x) => x.accountId !== item.accountId) : list));
      toast(action === 'approve' ? t('已通过并公开该头像') : t('已拒绝该头像'), action === 'approve' ? 'success' : 'info');
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setReviewBusy(''); }
  };

  const saveName = async () => {
    if (savingName) return;
    const next = name.trim();
    if (!next) { toast(t('代号不能为空'), 'warn'); return; }
    if (next === info.name) return;
    setSavingName(true);
    try {
      await updateProfile({ name: next });
      toast(t('代号已更新'), 'success');
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setSavingName(false); }
  };

  const onPickFile = (e) => {
    const file = e.currentTarget?.files?.[0];
    if (e.currentTarget) e.currentTarget.value = '';
    if (!file) return;
    if (!/^image\/(png|jpeg|webp)$/.test(file.type)) { toast(t('请选择 PNG / JPEG / WebP 图片'), 'warn'); return; }
    if (file.size > 8 * 1024 * 1024) { toast(t('图片过大（最大 8 MB）'), 'warn'); return; }
    const url = URL.createObjectURL(file);
    const img = new Image();
    img.onload = () => {
      if (crop?.url) URL.revokeObjectURL(crop.url);
      setCrop({ url, w: img.naturalWidth || img.width, h: img.naturalHeight || img.height });
    };
    img.onerror = () => { URL.revokeObjectURL(url); toast(t('头像读取失败'), 'error'); };
    img.src = url;
  };

  const closeCrop = () => {
    if (crop?.url) URL.revokeObjectURL(crop.url);
    setCrop(null);
  };

  const submitCropped = async (dataUrl) => {
    if (savingAvatar) return;
    setSavingAvatar(true);
    try {
      await updateProfile({ avatar: dataUrl });
      toast(t('头像已提交审核，通过前仅你自己可见'), 'success');
      closeCrop();
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setSavingAvatar(false); }
  };

  const clearAvatar = async () => {
    if (savingAvatar) return;
    setSavingAvatar(true);
    try {
      await updateProfile({ avatar: null });
      toast(t('头像已清除'), 'success');
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setSavingAvatar(false); }
  };

  const changePw = async () => {
    if (pwBusy) return;
    if (!curPw || !newPw) { toast(t('请填写当前密码与新密码'), 'warn'); return; }
    if (newPw.length < 8) { toast(t('密码至少 8 位，且不能含控制字符'), 'warn'); return; }
    setPwBusy(true);
    try {
      await changePassword(curPw, newPw);
      setCurPw(''); setNewPw('');
      toast(t('密码已修改，其他设备上的登录已失效'), 'success');
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setPwBusy(false); }
  };

  const uploadCloud = async () => {
    if (cloudBusy) return;
    setCloudBusy('up');
    try {
      await pushPrefs();
      toast(t('本机存档已上传到账号'), 'success');
    } catch (err) {
      toast(accountErrorText(err), 'error');
    } finally { setCloudBusy(''); }
  };

  const downloadCloud = async () => {
    if (cloudBusy) return;
    const ok = await confirmDialog({
      title: t('从云端恢复存档'),
      text: t('将用账号云存档覆盖本机的设置、干员调配、持有、自选、皮肤与统计数据，并刷新页面。'),
      okText: t('恢复并刷新'), cancelText: t('取消'), danger: true,
    });
    if (!ok) return;
    setCloudBusy('down');
    try {
      await downloadCloudPrefs();
      toast(t('已恢复云端存档'), 'success');
    } catch (err) {
      toast(accountErrorText(err), 'error');
      setCloudBusy('');
    }
  };

  const refreshRecords = async () => {
    if (recordsBusy) return;
    setRecordsBusy(true);
    try { await loadRecords(); } catch (err) { toast(accountErrorText(err), 'error'); }
    finally { setRecordsBusy(false); }
  };

  const doLogout = async () => {
    await logout();
    toast(t('已退出登录'), 'info');
    onClose?.();
  };

  const records = Array.isArray(acc.records) ? acc.records : null;
  const cloud = acc.cloud || { status: 'idle', at: 0 };
  const cloudText = cloud.status === 'syncing' ? t('同步中…')
    : cloud.status === 'synced' ? t('已同步（{time}）', { time: fmtTime(cloud.at) })
    : cloud.status === 'error' ? t('同步失败，可手动上传重试')
    : t('云存档会在设置、编队、收藏、皮肤与统计变化时自动上传');
  const avatarStatus = info.avatarStatus || 'none';
  const avatarStatusText = avatarStatus === 'pending' ? t('头像审核中：通过前仅你自己能看到')
    : avatarStatus === 'rejected' ? t('上次提交的头像未通过审核，已恢复之前的头像')
    : avatarStatus === 'approved' ? t('头像已通过审核，所有玩家可见')
    : '';

  return html`<div class="account-center">
    <section class="account-head">
      <${AvatarFrame} name=${info.name || info.username} src=${info.avatar || undefined} size="xl" />
      <div class="account-head__info">
        <div class="account-head__name">${info.name || info.username}<${MicroLabel}>${info.username}<//></div>
        <div class="account-head__meta">
          <span>ID <b class="num">${info.id}</b></span>
          <span>${t('注册于 {time}', { time: fmtTime(info.createdAt) })}</span>
          <span class="account-online"><i></i>${t('已登录')}</span>
        </div>
      </div>
    </section>

    <section class="account-sec">
      <div class="account-sec__title"><${MicroLabel}>PROFILE<//><span>${t('个人资料')}</span></div>
      <div class="account-row">
        <${TextField} label=${t('游戏内代号')} micro="CALLSIGN" value=${name} onInput=${setName} maxLength=${12} size="sm"
          onEnter=${saveName} icon="user" />
        <${Button} variant="secondary" size="sm" loading=${savingName} disabled=${!name.trim() || name.trim() === info.name}
          onClick=${saveName}>${t('保存代号')}<//>
      </div>
      <div class="account-row account-row--avatar">
        <input ref=${fileRef} type="file" accept="image/png,image/jpeg,image/webp" class="account-file" hidden onChange=${onPickFile} />
        <${Button} variant="secondary" size="sm" icon="image" loading=${savingAvatar}
          onClick=${() => fileRef.current?.click()}>${t('更换头像')}<//>
        ${(info.avatar || avatarStatus === 'pending') ? html`<${Button} variant="ghost" size="sm" disabled=${savingAvatar} onClick=${clearAvatar}>${t('清除头像')}<//>` : null}
        <span class="account-hint">${t('支持 PNG / JPEG / WebP，上传前手动裁剪为 128×128')}</span>
      </div>
      ${avatarStatusText ? html`<p class=${`account-avatar-status is-${avatarStatus}`}>${avatarStatusText}</p>` : null}
      ${crop ? html`<${AvatarCropper} src=${crop.url} imgW=${crop.w} imgH=${crop.h} busy=${savingAvatar}
        onCancel=${closeCrop} onConfirm=${submitCropped} />` : null}
    </section>

    <section class="account-sec">
      <div class="account-sec__title"><${MicroLabel}>CLOUD SAVE<//><span>${t('云存档')}</span></div>
      <p class=${`account-cloud is-${cloud.status}`}>${cloud.status === 'syncing' ? html`<${Spinner} size="sm" />` : null}${cloudText}</p>
      <div class="account-row">
        <${Button} variant="secondary" size="sm" loading=${cloudBusy === 'up'} disabled=${!!cloudBusy}
          onClick=${uploadCloud}>${t('上传本机存档')}<//>
        <${Button} variant="secondary" size="sm" loading=${cloudBusy === 'down'} disabled=${!!cloudBusy}
          onClick=${downloadCloud}>${t('从云端恢复')}<//>
        <span class="account-hint">${t('同步范围：设置、干员调配、持有、自选、皮肤、名片干员、统计数据')}</span>
      </div>
    </section>

    <section class="account-sec">
      <div class="account-sec__title"><${MicroLabel}>MATCH HISTORY<//><span>${t('对局战绩')}</span>
        <${Button} variant="ghost" size="sm" icon="refresh" loading=${recordsBusy} onClick=${refreshRecords} class="account-mini">${t('刷新')}<//>
      </div>
      ${records == null
        ? html`<p class="account-hint"><${Spinner} size="sm" /> ${t('加载中…')}</p>`
        : records.length === 0
          ? html`<p class="account-hint">${t('暂无对局记录：以该账号完成一局非测试模拟后，结算会记在这里。')}</p>`
          : html`<ul class="account-records">
              ${records.slice(0, 20).map((rec) => {
                const self = rec.self && typeof rec.self === 'object' ? rec.self : null;
                const won = self ? self.victory === true : rec.victory === true;
                const mode = MODE_NAMES[rec.mode] || rec.mode || '';
                const diff = DIFF_NAMES[rec.difficulty] || rec.difficulty || '';
                const players = Array.isArray(rec.players) ? rec.players : [];
                const mates = players.filter((p) => p && !p.isBot).map((p) => p.name).filter(Boolean);
                const rounds = Number(self?.roundsPassed ?? rec.roundsPassed);
                return html`<li key=${rec.id || `${rec.at}-${rec.code}`} class=${`account-record${won ? ' is-win' : ' is-lose'}`}>
                  <div class="account-record__main">
                    <span class=${`account-record__tag${won ? ' is-win' : ' is-lose'}`}>${won ? t('胜利') : t('失败')}</span>
                    <span class="account-record__mode">${mode}${diff ? ` · ${diff}` : ''}</span>
                    <span class="account-record__round">${t('推进 {n} 回合', { n: Number.isFinite(rounds) ? rounds : 0 })}</span>
                    ${Number.isFinite(rec.durationMs) ? html`<span class="account-record__dur num">${fmtDuration(rec.durationMs)}</span>` : null}
                  </div>
                  <div class="account-record__meta">
                    <span>${fmtTime(rec.at)}</span>
                    ${rec.code ? html`<span>${t('同盟')} ${rec.code}</span>` : null}
                    ${mates.length ? html`<span>${t('队伍')}：${mates.join('、')}</span>` : null}
                  </div>
                </li>`;
              })}
            </ul>`}
    </section>

    <section class="account-sec">
      <div class="account-sec__title"><${MicroLabel}>PASSWORD<//><span>${t('修改密码')}</span></div>
      <div class="account-row account-row--pw">
        <${TextField} label=${t('当前密码')} micro="CURRENT" type="password" value=${curPw} onInput=${setCurPw} maxLength=${64} size="sm" icon="key" />
        <${TextField} label=${t('新密码')} micro="NEW" type="password" value=${newPw} onInput=${setNewPw} maxLength=${64} size="sm"
          placeholder=${t('至少 8 位')} onEnter=${changePw} icon="key" />
        <${Button} variant="secondary" size="sm" loading=${pwBusy} disabled=${!curPw || !newPw} onClick=${changePw}>${t('修改')}<//>
      </div>
    </section>

    ${info.admin ? html`<section class="account-sec account-review">
      <div class="account-sec__title"><${MicroLabel}>AVATAR REVIEW<//><span>${t('头像审核区')}</span>
        <${Button} variant="ghost" size="sm" icon="refresh" loading=${reviewBusy === 'list'} onClick=${refreshReview} class="account-mini">${t('刷新')}<//>
      </div>
      ${reviewError ? html`<p class="account-hint account-error">${reviewError}</p>` : null}
      ${reviewItems == null
        ? html`<p class="account-hint"><${Spinner} size="sm" /> ${t('加载中…')}</p>`
        : reviewItems.length === 0
          ? html`<p class="account-hint">${t('暂无待审核的头像')}</p>`
          : html`<ul class="account-review__list">
              ${reviewItems.map((it) => html`<li key=${it.accountId} class="account-review__item">
                <img class="account-review__img" src=${it.dataUrl} alt="" />
                <div class="account-review__info">
                  <b>${it.name || it.username}</b>
                  <span>${it.username} · ${fmtTime(it.submittedAt)}</span>
                </div>
                <div class="account-review__actions">
                  <${Button} variant="secondary" size="sm" loading=${reviewBusy === it.accountId} disabled=${!!reviewBusy}
                    onClick=${() => doReview(it, 'approve')}>${t('通过')}<//>
                  <${Button} variant="ghost" size="sm" disabled=${!!reviewBusy}
                    onClick=${() => doReview(it, 'reject')}>${t('拒绝')}<//>
                </div>
              </li>`)}
            </ul>`}
    </section>` : null}

    <footer class="account-foot">
      <span class="account-hint">${t('游戏内身份 ID')}：<b class="num">${info.playerId || '—'}</b></span>
      <${Button} variant="ghost" size="sm" icon="exit" onClick=${doLogout} data-testid="account-logout">${t('退出登录')}<//>
    </footer>
  </div>`;
}
