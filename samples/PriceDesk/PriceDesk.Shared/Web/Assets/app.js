'use strict';

const $ = id => document.getElementById(id);
const money = cents => new Intl.NumberFormat('cs-CZ', { style: 'currency', currency: 'CZK', maximumFractionDigits: 2 }).format(cents / 100);
const date = value => new Date(value).toLocaleString('cs-CZ');
const stateNames = { AwaitingApproval: 'Čeká na schválení', Succeeded: 'Provedeno a ověřeno', Rejected: 'Zamítnuto', Denied: 'Zablokováno pravidly', Ready: 'Připraveno', Executing: 'Probíhá / čeká na recovery', OutcomeUnknown: 'Nepotvrzený výsledek', Verifying: 'Ověřování', Expired: 'Vypršelo', Superseded: 'Zastaralý návrh', Failed: 'Neprovedeno', VerificationFailed: 'Ověření nesouhlasí', EvaluationFailed: 'Vyhodnocení nedostupné', Submitted: 'Přijato', Cancelled: 'Zrušeno' };
let info;
let products = [];
let pendingManual = null;

function node(tag, text, className) {
  const element = document.createElement(tag);
  if (text !== undefined) element.textContent = text;
  if (className) element.className = className;
  return element;
}

function notify(message, error = false) {
  $('notice').textContent = message;
  $('notice').className = error ? 'notice error' : 'notice';
  $('notice').hidden = false;
}

async function api(path, body) {
  const response = await fetch(path, {
    method: body === undefined ? 'GET' : 'POST',
    headers: { 'X-PriceDesk-Actor': $('actor').value, ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) })
  });
  const result = await response.json().catch(() => ({ message: 'Server nevrátil platnou odpověď. Návrh neopakuj s novým klíčem; zkontroluj jeho stav.' }));
  if (!response.ok) throw new Error(result.message || result.code || `HTTP ${response.status}`);
  return result;
}

function requestFor(change) {
  return { change, idempotencyKey: crypto.randomUUID(), expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString() };
}

async function busy(button, operation) {
  button.disabled = true;
  try { await operation(); }
  catch (error) { notify(error.message || 'Operace se nezdařila.', true); }
  finally { button.disabled = false; }
}

function selectProduct(id) {
  const product = products.find(item => item.id === id);
  if (!product) return;
  $('product').value = id;
  $('price').value = (product.priceCents / 100).toFixed(2);
  $('version').value = product.version;
  pendingManual = null;
}

function renderCatalog() {
  $('products').replaceChildren();
  for (const product of products) {
    const card = node('div', undefined, 'product');
    const description = node('div');
    description.append(node('h3', product.name), node('small', `${product.id} · verze ${product.version}`));
    const amounts = node('div');
    amounts.append(node('div', money(product.priceCents), 'price'), node('div', `Nákupní ${money(product.costCents)}`, 'cost'));
    card.append(description, amounts);
    $('products').append(card);
  }
  if (!$('product').options.length) {
    for (const product of products) {
      const option = node('option', product.name); option.value = product.id; $('product').append(option);
    }
    selectProduct(products.find(item => item.id === 'GRINDER')?.id || products[0]?.id);
  }
}

function renderReceipts(receipts) {
  $('receipts').replaceChildren();
  for (const receipt of receipts) {
    const row = node('tr');
    [products.find(item => item.id === receipt.productId)?.name || receipt.productId,
      money(receipt.previousPriceCents), money(receipt.newPriceCents), receipt.changedBy, receipt.note, date(receipt.changedAt)]
      .forEach(text => row.append(node('td', text)));
    $('receipts').append(row);
  }
  if (!receipts.length) {
    const cell = node('td', 'Zatím se nezměnila žádná cena.'); cell.colSpan = 6;
    const row = node('tr'); row.append(cell); $('receipts').append(row);
  }
}

async function showAudit(id, button) {
  await busy(button, async () => {
    const history = await api(`/api/requests/${id}/history`);
    $('audit-events').replaceChildren();
    for (const event of history.events || []) {
      const block = node('div', undefined, 'audit-event');
      block.append(node('strong', `${event.sequence}. ${event.type}`), node('p', `${event.actorId} · ${date(event.at)} · ${event.code}`));
      let metadata = event.safeMetadataJson;
      try { metadata = JSON.stringify(JSON.parse(metadata), null, 2); } catch { /* Display the original text safely. */ }
      block.append(node('pre', metadata));
      $('audit-events').append(block);
    }
    $('audit-dialog').showModal();
  });
}

function renderRequests(requests) {
  $('request-count').textContent = info.governed ? `${requests.length} posledních návrhů` : 'Přímý zápis';
  $('requests').replaceChildren();
  if (!requests.length) {
    $('requests').append(node('div', info.governed
      ? 'Tady se objeví návrhy AI i ruční změny. Sleva nad 15 % počká na jiného člověka.'
      : 'Tato varianta nemá frontu schválení. Spuštěný AI návrh se po validaci zapíše přímo do katalogu. Záznam úspěšného zápisu najdeš níže.', 'empty'));
  }
  for (const request of requests) {
    const card = node('article', undefined, 'request');
    const summary = node('div');
    const product = products.find(item => item.id === request.change.productId);
    summary.append(node('h3', `${product?.name || request.change.productId} → ${money(request.change.newPriceCents)}`));
    summary.append(node('span', stateNames[request.state] || request.state,
      `pill ${request.state === 'AwaitingApproval' ? 'warn' : request.state === 'Succeeded' ? 'success' : ''}`));
    summary.append(node('p', request.change.note));
    if (request.policyMessage) summary.append(node('p', request.policyMessage));
    summary.append(node('p', `Navrhl ${request.proposer}${request.onBehalfOf ? ' za ' + request.onBehalfOf : ''} · ${date(request.submittedAt)}`, 'meta'));
    if (request.approvalDeadline) summary.append(node('p', `Schválení platí do ${date(request.approvalDeadline)}`, 'meta'));
    const audit = node('button', 'Zobrazit auditní historii', 'text-button');
    audit.addEventListener('click', () => showAudit(request.actionId, audit)); summary.append(audit);
    const controls = node('div', undefined, 'request-controls');
    if (request.state === 'AwaitingApproval') {
      const reason = node('input'); reason.value = 'Cena a důvod změny zkontrolovány'; reason.maxLength = 300;
      reason.setAttribute('aria-label', 'Důvod rozhodnutí');
      const buttons = node('div', undefined, 'actions');
      for (const [endpoint, text, style] of [['approve', 'Schválit a provést', 'primary'], ['reject', 'Zamítnout', 'secondary reject']]) {
        const button = node('button', text, style);
        button.addEventListener('click', () => busy(button, async () => {
          const result = await api(`/api/requests/${request.actionId}/${endpoint}`, { revision: request.revision, reason: reason.value });
          notify(result.message); await refresh();
        }));
        buttons.append(button);
      }
      controls.append(reason, buttons);
    } else if (request.state === 'Ready') {
      const button = node('button', 'Provést připravený návrh', 'primary');
      button.addEventListener('click', () => busy(button, async () => {
        const result = await api(`/api/requests/${request.actionId}/execute`, {}); notify(result.message); await refresh();
      })); controls.append(button);
    }
    card.append(summary, controls); $('requests').append(card);
  }
}

async function refresh() {
  const [catalog, receipts, requests] = await Promise.all([api('/api/products'), api('/api/receipts'), info.governed ? api('/api/requests') : []]);
  products = catalog; renderCatalog(); renderReceipts(receipts); renderRequests(requests);
}

$('ai-form').addEventListener('submit', event => {
  event.preventDefault();
  busy($('plan'), async () => {
    $('suggestions').replaceChildren();
    notify('Lokální model připravuje ceny. Katalog se zatím nemění.');
    const changes = await api('/api/ai/proposals', { prompt: $('prompt').value });
    for (const change of changes) {
      const product = products.find(item => item.id === change.productId);
      const card = node('div', undefined, 'suggestion');
      card.append(node('strong', `${product?.name || change.productId}: ${money(change.newPriceCents)}`));
      card.append(node('p', `${change.note} · podkladová verze ${change.expectedVersion}`));
      const button = node('button', info.governed ? 'Spustit AI návrh přes governance' : 'Provést AI návrh přímo', 'primary');
      const request = requestFor(change);
      button.addEventListener('click', async () => {
        let succeeded = false;
        await busy(button, async () => {
          const result = await api('/api/ai/changes', request);
          notify(result.message); succeeded = true; await refresh();
        });
        if (succeeded) { button.disabled = true; button.textContent = 'Návrh zpracován'; }
      });
      card.append(button); $('suggestions').append(card);
    }
    notify(`AI připravila ${changes.length} návrhů. Jejich spuštění vyvolá skutečnou operaci v této variantě.`);
  });
});

$('manual-form').addEventListener('input', () => { pendingManual = null; });
$('product').addEventListener('change', () => selectProduct($('product').value));
$('manual-form').addEventListener('submit', event => {
  event.preventDefault();
  busy(event.submitter, async () => {
    pendingManual ??= requestFor({ productId: $('product').value, newPriceCents: Math.round(Number($('price').value) * 100), expectedVersion: Number($('version').value), note: $('note').value });
    const result = await api('/api/changes', pendingManual);
    notify(result.message); await refresh(); selectProduct($('product').value);
  });
});
$('actor').addEventListener('change', () => { pendingManual = null; refresh().catch(error => notify(error.message, true)); });
$('refresh').addEventListener('click', () => busy($('refresh'), async () => { await refresh(); selectProduct($('product').value); }));
$('close-audit').addEventListener('click', () => $('audit-dialog').close());
$('export').addEventListener('click', () => busy($('export'), async () => {
  const response = await fetch('/api/export', { headers: { 'X-PriceDesk-Actor': $('actor').value } });
  if (!response.ok) throw new Error('Export se nezdařil.');
  const url = URL.createObjectURL(await response.blob()); const link = node('a'); link.href = url; link.download = 'prices.csv'; link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}));

(async () => {
  info = await api('/api/info');
  $('mode').textContent = info.mode; $('mode').classList.toggle('plain', !info.governed);
  $('headline').textContent = info.governed ? 'Pravidla rozhodnou.' : 'Aplikace zapíše.';
  $('mode-description').textContent = info.governed
    ? 'Sleva nad 15 % čeká na jiného člověka. Návrh, schválení, provedení i ověření mají trvalou historii.'
    : 'Stejné AI, katalog i základní validace. Spuštěné návrhy se ukládají přímo, bez schvalovacího workflow.';
  $('requests-description').textContent = info.governed
    ? 'Alice ani AI jednající za Alici si vlastní návrh neschválí. Přepni na Boba a porovnej cenu před rozhodnutím a po něm.'
    : 'Schvalování, životnost návrhu a audit jeho rozhodnutí by tato aplikace musela implementovat sama.';
  $('ai-status').textContent = info.aiEnabled ? info.aiModel : 'Model není nastaven';
  $('ai-setup').open = !info.aiEnabled;
  await refresh();
})().catch(error => notify(error.message, true));
