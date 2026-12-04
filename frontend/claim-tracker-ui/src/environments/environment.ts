// Settings that change between machines. Services read the API address from here,
// so it is written in one place instead of inside every HTTP call.
// 5080 is the port the .NET API listens on (the "http" launch profile).
export const environment = {
  apiBaseUrl: 'http://localhost:5080/api',
};
