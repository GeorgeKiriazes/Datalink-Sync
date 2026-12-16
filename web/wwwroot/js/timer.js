// Exact pauses for sending. Browsers slow down the timers of a page in the background, but not those of a worker.
onmessage = ({ data: { id, ms } }) => {
  const end = performance.now() + ms;
  const finish = () => { while (performance.now() < end); postMessage(id); };  // timers may run late, so the end is waited out
  if (ms > 6) setTimeout(finish, ms - 5); else finish();
};
