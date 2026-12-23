# Scan truth

Scores the scan ground and building steps on made-up sites whose answers are known exactly: houses dug into slopes,
walls the camera missed, terraces, walled gardens with hedges and cars, banks, turf roofs, trees, and rocky shores and outcrops with and without walls beside them. Each family draws sizes, slopes and defects from a seed.

```bash
dotnet run --project tools/MoleHill.ScanTruth -c Release -- --seeds=12 [--first=0] [--dump=folder] [--cut] [--see-past] [--sort] [--part]
```

Work on a method with seeds below 1000. Judge a finished one with `--first=1000`, and do not tune on what that shows.
Columns: building area taken for ground, ground taken for an object, vegetation taken for ground, 95th percentile
ground error, buildings found (half overlap), found without a review mark, and false buildings certain / for review.
`walls traced` counts true wall of at least 0.72 m, clear of buildings by 1.5 m, with a traced line within 1 m;
`false wall` is traced line with no true wall within 1 m. `--cut` and `--see-past` turn on the minimum-cut ground step
and the one-line wall tracer; `--sort` with `--cut` sorts the pieces and gives raised ground back; `--part` parts touching buildings at a step (no made-up site has any, so it changes nothing here).
The sites are simple and clean, so a good score here is necessary, never sufficient: real scans decide.
