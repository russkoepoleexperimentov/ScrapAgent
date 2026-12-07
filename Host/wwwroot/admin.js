const $ = (selector) => document.querySelector(selector);
const authView = $('#auth-view');
const appView = $('#app-view');
let setupRequired = true;

async function api(path, options = {}) {
  const response = await fetch(path, { credentials: 'same-origin', ...options, headers: { ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...options.headers } });
  if (response.status === 401) throw Object.assign(new Error('Требуется войти в панель администратора.'), { unauthenticated: true });
  if (!response.ok) {
    let detail = `Ошибка запроса (${response.status})`;
    try { const body = await response.json(); detail = body.message || body.error || detail; } catch {}
    throw new Error(detail);
  }
  if (response.status === 204) return null;
  return response.json();
}

function showAuth() {
  authView.classList.remove('hidden'); appView.classList.add('hidden'); $('#logout').classList.add('hidden');
  $('#auth-title').textContent = setupRequired ? 'Настройка администратора' : 'С возвращением';
  $('#auth-description').textContent = setupRequired ? 'Задайте пароль администратора, чтобы управлять регистрацией клиентских устройств.' : 'Войдите, чтобы проверить заявки и управлять подключёнными устройствами.';
  $('#auth-mode').textContent = setupRequired ? 'ПЕРВЫЙ ЗАПУСК' : 'АДМИНИСТРАТОР';
  $('#form-title').textContent = setupRequired ? 'Пароль администратора' : 'Вход в панель';
  $('#password-hint').textContent = setupRequired ? 'Используйте не менее 12 символов.' : 'Введите пароль администратора.';
  $('#password').setAttribute('autocomplete', setupRequired ? 'new-password' : 'current-password');
  $('#password').minLength = setupRequired ? 12 : 1;
  $('#auth-submit').textContent = setupRequired ? 'Создать аккаунт' : 'Войти';
}

function showApp() { authView.classList.add('hidden'); appView.classList.remove('hidden'); $('#logout').classList.remove('hidden'); }
function date(value) { return value ? new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value)) : '—'; }
function node(tag, className, text) { const el = document.createElement(tag); if (className) el.className = className; if (text !== undefined) el.textContent = text; return el; }
function empty(container, text) { container.replaceChildren(node('div', 'empty', text)); }
function errorMessage(error) { if (error.unauthenticated) { showAuth(); return; } const box = $('#global-message'); box.textContent = error.message; box.classList.remove('hidden'); box.classList.add('error'); }
function clearMessage() { const box = $('#global-message'); box.classList.add('hidden'); box.classList.remove('error'); box.textContent = ''; }

async function loadDashboard() {
  clearMessage();
  const [dashboard, codes, requests, devices] = await Promise.all([
    api('/admin'), api('/admin/registration/codes'), api('/admin/registration/requests'), api('/admin/devices')
  ]);
  $('#stat-devices').textContent = dashboard.activeDevicesCount;
  $('#stat-requests').textContent = dashboard.pendingRequestsCount;
  $('#stat-codes').textContent = dashboard.activeRegistrationCodesCount;
  renderCodes(codes); renderRequests(requests); renderDevices(devices);
}

function renderCodes(codes) {
  const container = $('#codes-list'); container.replaceChildren();
  if (!codes.length) return;
  for (const code of codes) {
    const row = node('div', 'compact-item');
    const active = Number(code.status) === 1 || String(code.status).toLowerCase() === 'active';
    row.append(node('span', '', `Создан ${date(code.createdAt)}`), node('span', '', `${active ? 'Действует' : 'Использован или истёк'} · до ${date(code.expiresAt)}`)); container.append(row);
  }
}

function renderRequests(requests) {
  const container = $('#requests-list'); container.replaceChildren();
  const pending = requests.filter(item => Number(item.status) === 1 || String(item.status).toLowerCase() === 'pending');
  $('#request-count').textContent = pending.length;
  if (!pending.length) return empty(container, 'Новых заявок пока нет.');
  for (const request of pending) {
    const row = node('div', 'row'), main = node('div', 'row-main'), name = node('div', 'row-name', request.deviceName || 'Без имени'), meta = node('div', 'row-meta', `${deviceType(request.deviceType)} · Запрошено ${date(request.requestedAt)}${request.clientIdentifier ? ` · ${request.clientIdentifier}` : ''}`), actions = node('div', 'row-actions');
    main.append(name, meta); actions.append(actionButton('Отклонить', 'button button-quiet', () => act(`/admin/registration/requests/${request.id}/reject`, 'POST')), actionButton('Одобрить', 'button button-primary', () => act(`/admin/registration/requests/${request.id}/approve`, 'POST'))); row.append(main, actions); container.append(row);
  }
}

function renderDevices(devices) {
  const container = $('#devices-list'); container.replaceChildren();
  const active = devices.filter(item => Number(item.status) === 1 || String(item.status).toLowerCase() === 'active');
  if (!active.length) return empty(container, 'Подключённых устройств пока нет.');
  for (const device of active) {
    const row = node('div', 'row'), main = node('div', 'row-main'), name = node('div', 'row-name', device.name || 'Без имени'), meta = node('div', 'row-meta', `${deviceType(device.type)} · Добавлено ${date(device.createdAt)} · Последняя активность ${date(device.lastSeenAt)}`), actions = node('div', 'row-actions');
    main.append(name, meta); actions.append(node('span', 'badge', 'Активно'), actionButton('Отозвать', 'button button-quiet', () => act(`/admin/devices/${device.id}/revoke`, 'POST'))); row.append(main, actions); container.append(row);
  }
}

function deviceType(value) { return ({ 1: 'CLI', 2: 'Telegram', 3: 'Мобильное приложение', 4: 'Веб', 99: 'Другое' })[Number(value)] || String(value ?? 'Клиент'); }
function actionButton(text, className, callback) { const button = node('button', className, text); button.type = 'button'; button.addEventListener('click', callback); return button; }
async function act(path, method) { try { await api(path, { method }); await loadDashboard(); } catch (error) { errorMessage(error); } }

$('#auth-form').addEventListener('submit', async event => {
  event.preventDefault(); const button = $('#auth-submit'), error = $('#auth-error'); error.classList.add('hidden'); button.disabled = true;
  try {
    await api(setupRequired ? '/admin/account/setup' : '/admin/account/login', { method: 'POST', body: JSON.stringify({ password: $('#password').value }) });
    $('#password').value = ''; showApp(); await loadDashboard();
  } catch (reason) { error.textContent = reason.message; error.classList.remove('hidden'); }
  finally { button.disabled = false; }
});

$('#create-code').addEventListener('click', async () => {
  const button = $('#create-code'); button.disabled = true;
  try {
    const result = await api('/admin/registration/codes/create', { method: 'POST' });
    $('#code-value').textContent = result.code;
    $('#code-expiry').textContent = `Действует до ${date(result.expiresAt)}`;
    $('#new-code').classList.remove('hidden'); await loadDashboard(); $('#new-code').scrollIntoView({ behavior: 'smooth', block: 'center' });
  } catch (error) { errorMessage(error); }
  finally { button.disabled = false; }
});
$('#copy-code').addEventListener('click', async () => { try { await navigator.clipboard.writeText($('#code-value').textContent); $('#copy-code').textContent = 'Скопировано'; setTimeout(() => $('#copy-code').textContent = 'Копировать', 1600); } catch { $('#global-message').textContent = 'Не удалось скопировать автоматически. Выделите код и скопируйте его вручную.'; $('#global-message').classList.remove('hidden'); } });
$('#refresh').addEventListener('click', () => loadDashboard().catch(errorMessage));
$('#logout').addEventListener('click', async () => { try { await api('/admin/account/logout', { method: 'POST' }); setupRequired = false; showAuth(); } catch (error) { errorMessage(error); } });

(async () => {
  try { const info = await api('/admin/account/login'); setupRequired = info.setupRequired; if (setupRequired) showAuth(); else { try { await loadDashboard(); showApp(); } catch (error) { if (error.unauthenticated) showAuth(); else throw error; } } }
  catch (error) { errorMessage(error); }
})();
