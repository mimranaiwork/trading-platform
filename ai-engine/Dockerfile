FROM python:3.12-slim

WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends \
    libomp-dev curl \
    && rm -rf /var/lib/apt/lists/*

COPY ml-training/requirements.txt /app/ml-training/requirements.txt
RUN pip install --no-cache-dir -r /app/ml-training/requirements.txt

COPY ml-training/ /app/ml-training/
COPY ai-engine/   /app/ai-engine/

WORKDIR /app/ai-engine

EXPOSE 8001

ENV OMP_NUM_THREADS=1
ENV KMP_DUPLICATE_LIB_OK=TRUE

CMD ["python", "-m", "uvicorn", "main:app", "--host", "0.0.0.0", "--port", "8001", "--workers", "1"]