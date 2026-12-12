.PHONY: check check-schema check-dotnet check-docs check-workflows check-quality check-browser demo-mcp preview planning-lab

check: check-schema check-docs check-dotnet

check-schema:
	python3 scripts/check-contracts.py

check-dotnet:
	sh scripts/check-dotnet.sh

check-docs:
	python3 scripts/check-docs.py

check-workflows:
	sh scripts/check-workflows.sh

demo-mcp:
	sh scripts/demo-mcp.sh

preview:
	@sh scripts/preview-schedule.sh "$(or $(SCHEDULE),fixtures/labor-materials.json)"

planning-lab:
	@sh scripts/planning-lab.sh

check-quality:
	sh scripts/check-quality.sh

check-browser:
	npm run test:browser
