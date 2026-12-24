import http from 'k6/http';
import { check } from 'k6';

const baseUrl = __ENV.BASE_URL || 'http://localhost:5000';
const rate = Number(__ENV.RATE || 100);

// The limits come from "Load target" in docs/architecture/target-architecture.md.
export const options = {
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

export default function () {
  const response = http.get(`${baseUrl}/health`);
  check(response, { 'gateway is healthy': (r) => r.status === 200 });
}
