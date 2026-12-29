// Builds the page from gallery.json. Entries come from pull requests: only text nodes are written, never HTML.
const list = document.getElementById('list');
const search = document.getElementById('search');

function element(tag, text, parent) {
  const node = document.createElement(tag);
  node.textContent = text;
  parent.appendChild(node);
  return node;
}

fetch('gallery.json').then(response => response.json()).then(entries => {
  const cards = entries.map(entry => {
    const card = element('article', '', list);
    const image = element('img', '', card);
    image.src = 'images/' + entry.id + '.png';
    image.alt = entry.name;
    image.loading = 'lazy';
    element('h2', entry.name, card);
    element('p', entry.tags.join(', '), card).className = 'tags';
    const button = element('button', 'Copy code', card);
    button.addEventListener('click', () => navigator.clipboard.writeText(entry.code).then(
      () => { button.textContent = 'Copied'; },
      () => { window.prompt('Copy this code', entry.code); }));
    return [card, (entry.name + ' ' + entry.tags.join(' ')).toLowerCase()];
  });
  search.addEventListener('input', () => {
    const wanted = search.value.trim().toLowerCase();
    for (const [card, text] of cards) card.hidden = !text.includes(wanted);
  });
}).catch(() => { list.textContent = 'The gallery could not be loaded.'; });
