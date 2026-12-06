pipeline {
    agent any

    triggers {
        pollSCM('H/2 * * * *')
    }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Test') {
            steps {
                echo 'Chạy Unit Tests & Architecture Tests trong Docker (.NET 8 SDK)...'
                sh 'docker build --target test ./backend'
            }
        }

        stage('Build Images') {
            steps {
                echo 'Build Docker images cho Backend và Frontend...'
                sh 'docker build --target final -t eduhub-api:latest ./backend'
                sh 'docker build -t eduhub-frontend:latest ./frontend'
            }
        }

        stage('Deploy') {
            when {
                anyOf {
                    branch 'main'
                    expression { return env.GIT_BRANCH == 'origin/main' || env.GIT_BRANCH == 'main' }
                }
            }
            steps {
                echo 'Triển khai hệ thống bằng Docker Compose trên nhánh main...'
                sh '''
                    if [ ! -f .env ]; then
                        cp .env.example .env
                    fi
                    docker compose up -d --build
                '''
            }
        }

        stage('Health Check') {
            when {
                anyOf {
                    branch 'main'
                    expression { return env.GIT_BRANCH == 'origin/main' || env.GIT_BRANCH == 'main' }
                }
            }
            steps {
                echo 'Kiểm tra sức khỏe dịch vụ EduHub API (/health)...'
                sh '''
                    for i in $(seq 1 15); do
                        if docker compose exec -T api curl -sf http://localhost:8080/health; then
                            echo ""
                            echo "API /health OK!"
                            exit 0
                        fi
                        echo "Đang chờ API sẵn sàng ($i/15)..."
                        sleep 3
                    done
                    echo "API /health không phản hồi!"
                    exit 1
                '''
            }
        }
    }

    post {
        success {
            echo 'Pipeline EduHub CI/CD hoàn tất thành công!'
        }
        failure {
            echo 'Pipeline EduHub CI/CD thất bại! Vui lòng kiểm tra log ở stage bị lỗi.'
        }
    }
}

