Sectorum Activity Observatory

1. Extract this folder.
2. Save your SQL export as activity.csv beside index.html.
3. Open a terminal in this folder and run:
   python3 -m http.server 8080 --bind 127.0.0.1
4. Open http://localhost:8080

Replace activity.csv and refresh the page to update. The CSV is fetched on
page load with browser caching disabled. No database or installation required.
Do not double-click index.html: browsers generally block folder CSV access
through file://. A missing or invalid CSV leaves the snapshot visible, with a
message. Manual imports are temporary and do not write files to disk.

CSV required columns: player_id,timestamp,galaxy,event_type
Optional: player_name,message,evidence_mode,event_id
Use ISO timestamps with Z or a timezone offset. Include column headers.
For public GalaxyLog news use evidence_mode=log_association, as in the supplied
SQL query. News can mention offline players. It does not establish retention.
Times display in Eastern Time; daily counts use UTC days.

The local server command binds only to your computer. Keep the folder private.
