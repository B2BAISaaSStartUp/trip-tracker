// The map of a trip, drawn with Leaflet and OpenStreetMap tiles. Used by LeafletMapRenderer.

// An exact version, with the hashes of exactly these files: the browser refuses anything else the CDN might send.
// A new version needs new hashes.
const leafletFiles = 'https://unpkg.com/leaflet@1.9.4/dist/';
const stylesheetIntegrity = 'sha256-p4NxAoJBhIIN+hmNHrzRCf9tD/miZyoHS5obTRR9BMY=';
const scriptIntegrity = 'sha256-20nQCchB9co0qIjJZRGuk2/Z9VM+kNiyxNV1lvTlZBo=';

const routeColor = '#594ae2';

let leaflet;

function addToHead(tag, properties) {
  return new Promise((resolve, reject) => {
    const element = Object.assign(document.createElement(tag), properties, { crossOrigin: 'anonymous' });
    element.onload = () => resolve();
    element.onerror = () => {
      element.remove();
      reject(new Error('Leaflet could not be loaded'));
    };
    document.head.appendChild(element);
  });
}

// Loaded once, when the first map is drawn; a failed load is tried again with the next map.
function loadLeaflet() {
  leaflet ??= Promise.all([
    addToHead('link', { rel: 'stylesheet', integrity: stylesheetIntegrity, href: `${leafletFiles}leaflet.css` }),
    addToHead('script', { integrity: scriptIntegrity, src: `${leafletFiles}leaflet.js` }),
  ])
    .then(() => window.L)
    .catch((error) => {
      leaflet = undefined;
      throw error;
    });

  return leaflet;
}

// Titles are written by users: they are set as text, never as HTML.
function popupContent(marker) {
  const title = document.createElement('strong');
  title.textContent = marker.title;
  const details = document.createElement('div');
  details.textContent = marker.details;
  const content = document.createElement('div');
  content.append(title, details);
  return content;
}

export async function createMap(container, route, markers) {
  const L = await loadLeaflet();
  const map = L.map(container);

  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>',
  }).addTo(map);

  const line = route.map((point) => [point.latitude, point.longitude]);
  if (line.length > 1) {
    L.polyline(line, { color: routeColor, weight: 4 }).addTo(map);
  } else if (line.length === 1) {
    L.circleMarker(line[0], { color: routeColor, radius: 6 }).addTo(map);
  }

  for (const marker of markers) {
    L.marker([marker.latitude, marker.longitude], { title: marker.title, alt: marker.title })
      .bindPopup(popupContent(marker))
      .addTo(map);
  }

  const places = line.concat(markers.map((marker) => [marker.latitude, marker.longitude]));
  map.fitBounds(places, { padding: [24, 24], maxZoom: 16 });

  // Leaflet notices only a resized window; opening or closing the drawer also changes the width of the map.
  const observer = new ResizeObserver(() => map.invalidateSize());
  observer.observe(container);

  return {
    dispose() {
      observer.disconnect();
      map.remove();
    },
  };
}
