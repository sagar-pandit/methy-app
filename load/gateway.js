import http from 'k6/http';
import exec from 'k6/execution';
import { check, fail } from 'k6';

const baseUrl = __ENV.BASE_URL || 'https://localhost:5001';
const rate = Number(__ENV.RATE || 100);
const restaurantsUrl = `${baseUrl}/api/v1/restaurants`;

// The limits come from "Load target" in docs/architecture/target-architecture.md.
export const options = {
  // The gateway uses this machine's development certificate, which k6 does not know.
  insecureSkipTLSVerify: true,
  scenarios: {
    gateway: {
      executor: 'ramping-arrival-rate',
      startRate: 0,
      timeUnit: '1s',
      preAllocatedVUs: Math.ceil(rate / 2),
      maxVUs: rate,
      stages: [
        { target: rate, duration: '15s' },
        { target: rate, duration: __ENV.DURATION || '30s' },
      ],
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<1000'],
    http_req_failed: ['rate<0.01'],
    dropped_iterations: ['count==0'],
  },
};

// Finds one restaurant to open, and stops the run early if the list cannot be read.
export function setup() {
  const response = http.get(restaurantsUrl);
  if (response.status !== 200) {
    fail(`The restaurant list answered ${response.status}.`);
  }
  return { restaurantUrl: `${restaurantsUrl}/${response.json('items.0.id')}` };
}

// One request each time, so that RATE is requests per second.
export default function ({ restaurantUrl }) {
  const url = exec.scenario.iterationInTest % 2 === 0 ? restaurantsUrl : restaurantUrl;
  const response = http.get(url);
  check(response, { 'answered with 200': (r) => r.status === 200 });
}
