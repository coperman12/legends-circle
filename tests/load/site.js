// Load test for The Legends Circle, run with k6 (see tests/load/run.sh).
// A visitor browses like a person: home, the legends, one player, the experiences, one experience, the journal.
// GET requests only: forms are rate limited per address, and a load test must not create accounts.
import http from 'k6/http';
import { check, group, sleep } from 'k6';

const BASE = (__ENV.BASE_URL || 'http://localhost:8080').replace(/\/$/, '');
const PROFILE = __ENV.PROFILE || 'smoke';

const profiles = {
  // A minute of one visitor: is everything up?
  smoke: { vus: 1, duration: '1m' },
  // An ordinary busy hour, compressed.
  load: { stages: [{ duration: '1m', target: 50 }, { duration: '3m', target: 50 }, { duration: '1m', target: 0 }] },
  // Up until it bends: where are the limits?
  stress: {
    stages: [
      { duration: '1m', target: 100 }, { duration: '2m', target: 200 }, { duration: '2m', target: 300 },
      { duration: '1m', target: 0 },
    ],
  },
  // A link shared somewhere popular.
  spike: { stages: [{ duration: '20s', target: 5 }, { duration: '10s', target: 300 }, { duration: '1m', target: 300 }, { duration: '20s', target: 0 }] },
  // The only one allowed on the shared production server: light, and short.
  live: { stages: [{ duration: '30s', target: 20 }, { duration: '1m', target: 20 }, { duration: '30s', target: 0 }] },
};

if (!profiles[PROFILE]) {
  throw new Error(`Unknown profile ${PROFILE}. Use one of: ${Object.keys(profiles).join(', ')}`);
}

export const options = {
  ...profiles[PROFILE],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<800'],
    'http_req_duration{page:player}': ['p(95)<800'],
    checks: ['rate>0.99'],
  },
};

const slugs = (html, prefix) => [...new Set([...html.matchAll(new RegExp(`href="${prefix}([a-z0-9-]+)"`, 'g'))].map((m) => m[1]))];
const pick = (list) => list[Math.floor(Math.random() * list.length)];

// Once, before the visitors arrive: which players, experiences and articles exist.
export function setup() {
  const legends = slugs(http.get(`${BASE}/legends`).body, '/legends/');
  const experiences = slugs(http.get(`${BASE}/experiences`).body, '/experiences/');
  const articles = slugs(http.get(`${BASE}/journal`).body, '/journal/');
  if (!legends.length || !experiences.length || !articles.length) {
    throw new Error(`Found ${legends.length} legends, ${experiences.length} experiences, ${articles.length} articles at ${BASE}`);
  }
  return { legends, experiences, articles };
}

function visit(path, page) {
  const response = http.get(`${BASE}${path}`, { tags: { page } });
  check(response, { [`${page} is 200`]: (r) => r.status === 200 });
  sleep(1 + Math.random() * 2);
}

export default function (data) {
  const culture = Math.random() < 0.5 ? 'en' : 'he';
  group('browse', () => {
    http.get(`${BASE}/culture/${culture}?returnUrl=%2F`, { tags: { page: 'home' }, redirects: 1 });
    visit('/', 'home');
    visit('/legends', 'legends');
    visit(`/legends/${pick(data.legends)}`, 'player');
    visit('/experiences', 'experiences');
    visit(`/experiences/${pick(data.experiences)}`, 'experience');
    visit('/journal', 'journal');
    visit(`/journal/${pick(data.articles)}`, 'article');
  });
}
