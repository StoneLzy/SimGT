-- Perfetto Trace Processor. Use the original frame times from CSV arguments.
-- Slice boundaries can differ by one microsecond because of rounding.
WITH frames AS (
  SELECT name, EXTRACT_ARG(arg_set_id, 'args.frame') AS frame,
    EXTRACT_ARG(arg_set_id, 'args.frame_us') AS elapsed,
    EXTRACT_ARG(arg_set_id, 'args.draw_us') AS draw_us,
    EXTRACT_ARG(arg_set_id, 'args.thread_us') AS thread_us,
    EXTRACT_ARG(arg_set_id, 'args.gpu_elapsed_us') AS gpu_us
  FROM slice WHERE name GLOB 'Pass *' AND dur > 0
), stalls AS (
  SELECT *, frame - row_number() OVER (PARTITION BY name ORDER BY frame) AS block
  FROM frames WHERE elapsed > 40000
)
SELECT name, min(frame) AS first_frame, count(*) AS frames,
  round(sum(elapsed) / 1e6, 3) AS duration_s,
  round(count(*) * 1e6 / sum(elapsed), 2) AS fps,
  round(max(elapsed) / 1000.0, 3) AS peak_ms,
  round(avg(thread_us) / 1000.0, 3) AS thread_ms,
  round(avg(draw_us) / 1000.0, 3) AS draw_ms,
  round(avg(gpu_us) / 1000.0, 3) AS gl_ms
FROM stalls GROUP BY name, block
ORDER BY sum(elapsed) DESC, first_frame LIMIT 10;
