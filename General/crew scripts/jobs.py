import pandas as pd
import numpy as np

# List of jobs
jobs = ['crewScavenger', 'crewScienceOfficer', 'crewTacticalOfficer', 'crewCommunicationsOfficer', 'crewCaptain', 'crewChiefEngineer', 'crewSecurityChief', 'crewHelmsman', 'crewMedicalOfficer', 'crewNavigator', 'crewCargoSpecialist', 'crewDiplomat', 'crewOperationsExpert', 'crewBountyHunter', 'crewImporterExporter']

# Read the CSV file with 'cp1252' encoding
df = pd.read_csv('crew.csv', encoding='cp1252')

# Calculate the number of rows for each job
num_rows = len(df) // len(jobs)

# Create a list with each job repeated num_rows times
job_column = np.repeat(jobs, num_rows)

# If there are leftover rows, add extra jobs to the list
leftover_rows = len(df) % len(jobs)
if leftover_rows:
    job_column = np.append(job_column, jobs[:leftover_rows])

# Shuffle the jobs to ensure they are randomly distributed
np.random.shuffle(job_column)

# Add the job column to the dataframe
df['Job'] = job_column

# Save the dataframe to a new CSV file
df.to_csv('output.csv', index=False)
